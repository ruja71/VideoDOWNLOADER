using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;

namespace VideoDownloader.Infrastructure.Providers.YtDlpProvider;

public class YtDlpProvider : IVideoProvider
{
    private readonly string _ytDlpPath;

    public YtDlpProvider(string? ytDlpPath = null)
    {
        _ytDlpPath = ytDlpPath ?? LocateYtDlp();
    }

    public bool CanHandle(string url) => !string.IsNullOrEmpty(_ytDlpPath) && File.Exists(_ytDlpPath);

    public async Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        var json = await RunYtDlpAsync(["--dump-json", url], ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var title = root.TryGetProperty("title", out var t) ? t.GetString() ?? "Untitled" : "Untitled";
        var duration = root.TryGetProperty("duration", out var d) ? d.GetDouble() : 0;

        var rawFormats = new List<(string streamUrl, string label, string container, int? width, int? height, long? bitrate, bool isVideoOnly, bool isAudioOnly, string vcodec)>();
        if (root.TryGetProperty("formats", out var fmtArray))
        {
            foreach (var fmt in fmtArray.EnumerateArray())
            {
                var formatId = fmt.TryGetProperty("format_id", out var fid) ? fid.GetString() ?? "" : "";
                var ext = fmt.TryGetProperty("ext", out var e) ? e.GetString() ?? "mp4" : "mp4";
                var label = fmt.TryGetProperty("format_note", out var fn) ? fn.GetString() ?? formatId : formatId;
                var width = fmt.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetInt32() : (int?)null;
                var height = fmt.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : (int?)null;
                var vcodec = fmt.TryGetProperty("vcodec", out var vc) ? vc.GetString() ?? "" : "";
                var acodec = fmt.TryGetProperty("acodec", out var ac) ? ac.GetString() ?? "" : "";
                var tbr = fmt.TryGetProperty("tbr", out var tb) && tb.ValueKind == JsonValueKind.Number ? tb.GetDouble() : (double?)null;

                if (formatId.Contains("none") && (string.IsNullOrEmpty(vcodec) || vcodec == "none"))
                    continue;

                var resolvedUrl = fmt.TryGetProperty("url", out var su) ? su.GetString() ?? formatId : formatId;

                var isVideoOnly = !string.IsNullOrEmpty(vcodec) && vcodec != "none" && (string.IsNullOrEmpty(acodec) || acodec == "none");
                var isAudioOnly = (string.IsNullOrEmpty(vcodec) || vcodec == "none") && !string.IsNullOrEmpty(acodec) && acodec != "none";

                var bitrate = tbr.HasValue ? (long)(tbr.Value * 1000) : (long?)null;

                rawFormats.Add((resolvedUrl, label, ext, width, height, bitrate, isVideoOnly, isAudioOnly, vcodec));
            }
        }

        // Deduplicate: best stream per height for video, best audio stream
        var bestByHeight = new Dictionary<int, (string streamUrl, string label, string container, int? width, long? bitrate)>();
        (string streamUrl, string label, string container, long? bitrate)? bestAudio = null;

        foreach (var (streamUrl, label, container, width, height, bitrate, isVideoOnly, isAudioOnly, vcodec) in rawFormats)
        {
            if (isAudioOnly)
            {
                if (bestAudio is null || (bitrate ?? 0) > (bestAudio.Value.bitrate ?? 0))
                    bestAudio = (streamUrl, label, container, bitrate);
            }
            else if (height.HasValue)
            {
                if (!bestByHeight.TryGetValue(height.Value, out var existing) || (bitrate ?? 0) > (existing.bitrate ?? 0))
                {
                    var codecName = vcodec switch
                    {
                        var c when c.Contains("av01") => "AV1",
                        var c when c.Contains("vp9") || c.Contains("vp09") => "VP9",
                        var c when c.Contains("hev1") || c.Contains("hvc1") || c.Contains("hevc") => "H.265",
                        var c when c.Contains("avc1") || c.Contains("h264") || c.Contains("x264") => "H.264",
                        _ => vcodec
                    };
                    var displayLabel = $"{codecName} {height}p";
                    if (isVideoOnly)
                        displayLabel += " (video only)";
                    if (bitrate.HasValue)
                        displayLabel += $" [{bitrate.Value / 1000:F0}kbps]";
                    bestByHeight[height.Value] = (streamUrl, displayLabel, container, width, bitrate);
                }
            }
        }

        var formats = new List<MediaStream>();
        foreach (var kv in bestByHeight.OrderByDescending(kv => kv.Key))
        {
            var (streamUrl, label, container, width, bitrate) = kv.Value;
            formats.Add(new MediaStream
            {
                Url = streamUrl,
                Label = label,
                Container = container,
                Width = width,
                Height = kv.Key,
                Bitrate = bitrate,
                IsVideoOnly = true,
                IsAudioOnly = false
            });
        }

        if (bestAudio.HasValue)
        {
            var (streamUrl, label, container, bitrate) = bestAudio.Value;
            formats.Add(new MediaStream
            {
                Url = streamUrl,
                Label = label,
                Container = container,
                Bitrate = bitrate,
                IsVideoOnly = false,
                IsAudioOnly = true
            });
        }

        return new VideoMetadata
        {
            Url = url,
            Title = title,
            Duration = TimeSpan.FromSeconds(duration),
            ThumbnailUrl = root.TryGetProperty("thumbnail", out var thumb) ? thumb.GetString() ?? "" : "",
            Streams = formats
        };
    }

    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        yield return new DownloadProgress { CurrentOperation = "Starting yt-dlp download...", Percent = 0 };

        var outputDir = Path.GetDirectoryName(outputPath) ?? ".";
        if (!Directory.Exists(outputDir))
            Directory.CreateDirectory(outputDir);

        var psi = new ProcessStartInfo(_ytDlpPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add(outputPath);
        psi.ArgumentList.Add("--newline");
        psi.ArgumentList.Add(url);
        using var process = new Process { StartInfo = psi };
        process.Start();

        // Drain stderr asynchronously to avoid deadlocks (stdout has the progress)
        var stderrTask = process.StandardError.ReadToEndAsync();

        var lastProgress = 0.0;
        string? line;
        while (!ct.IsCancellationRequested && (line = await process.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false)) is not null)
        {
            var pct = ParseProgress(line);
            if (pct.HasValue)
            {
                if (pct.Value > lastProgress || lastProgress == 0)
                {
                    lastProgress = pct.Value;
                    var dp = new DownloadProgress { Percent = pct.Value, CurrentOperation = $"Downloading... {pct.Value:F1}%" };
                    progress?.Report(dp);
                    yield return dp;
                }
            }
            else if (line.Contains("[download]") && line.Contains("Destination"))
            {
                var dp = new DownloadProgress { CurrentOperation = "Downloading...", Percent = 0 };
                progress?.Report(dp); yield return dp;
            }
            else if (line.Contains("[Merger]") || line.Contains("Merging"))
            {
                progress?.Report(new DownloadProgress { CurrentOperation = "Merging formats...", Percent = lastProgress });
            }
            else if (line.Contains("[ExtractAudio]") || line.Contains("Extracting audio"))
            {
                progress?.Report(new DownloadProgress { CurrentOperation = "Extracting audio...", Percent = lastProgress });
            }
            else if (!string.IsNullOrWhiteSpace(line))
            {
                var msg = line.Trim();
                if (msg.Length > 60) msg = msg[..60] + "...";
                progress?.Report(new DownloadProgress { CurrentOperation = msg, Percent = lastProgress });
            }
        }

        ct.ThrowIfCancellationRequested();
        await stderrTask.ConfigureAwait(false); // drain remaining stderr before WaitForExit
        await process.WaitForExitAsync(ct).ConfigureAwait(false);

        if (process.ExitCode == 0)
        {
            progress?.Report(new DownloadProgress { Percent = 100, CurrentOperation = "Done" });
            yield return new DownloadProgress { Percent = 100, CurrentOperation = "Done" };
        }
        else
        {
            yield return new DownloadProgress { Percent = lastProgress, CurrentOperation = "Download failed" };
        }
    }

    private async Task<string> RunYtDlpAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_ytDlpPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in arguments)
            psi.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = psi };
        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync(ct);
        var error = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"yt-dlp failed: {error}");

        return output;
    }

    private static double? ParseProgress(string line)
    {
        if (!line.Contains("[download]")) return null;

        var match = System.Text.RegularExpressions.Regex.Match(line,
            @"(\d+\.?\d*)%\s*of\s*~?([\d.]+)\s*(KiB|MiB|GiB)");
        if (match.Success && double.TryParse(match.Groups[1].Value,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var pct))
        {
            return Math.Min(pct, 100);
        }

        match = System.Text.RegularExpressions.Regex.Match(line, @"(\d+\.?\d*)%");
        if (match.Success && double.TryParse(match.Groups[1].Value,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var simplePct))
        {
            return Math.Min(simplePct, 100);
        }

        return null;
    }

    private static string FormatSize(long bytes)
    {
        return bytes switch
        {
            < 1024 => $"{bytes} B",
            < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
            < 1024 * 1024 * 1024 => $"{bytes / (1024.0 * 1024):F1} MB",
            _ => $"{bytes / (1024.0 * 1024 * 1024):F2} GB"
        };
    }

    private static string LocateYtDlp()
    {
        var candidates = new[]
        {
            "yt-dlp.exe",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "yt-dlp.exe")
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path)) return Path.GetFullPath(path);
        }

        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "where",
                Arguments = "yt-dlp",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is not null)
            {
                var result = proc.StandardOutput.ReadLine();
                if (!string.IsNullOrEmpty(result) && File.Exists(result))
                    return result;
            }
        }
        catch { }

        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "which",
                Arguments = "yt-dlp",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is not null)
            {
                var result = proc.StandardOutput.ReadLine();
                if (!string.IsNullOrEmpty(result) && File.Exists(result))
                    return result;
            }
        }
        catch { }

        return "yt-dlp.exe";
    }
}
