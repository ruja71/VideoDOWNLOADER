using System.Globalization;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Models;
using VideoDownloader.Infrastructure.Models;

namespace VideoDownloader.Infrastructure.MediaEngine;

/// <summary>Wraps FFmpeg process execution for media operations: merging streams, converting formats, and concatenating chunks.</summary>
public class FFmpegWrapper
{
    private readonly string _ffmpegPath;
    private readonly GpuConfiguration _gpuConfig;

    /// <param name="ffmpegPath">Path to ffmpeg.exe. If null, auto-locates via PATH or common locations.</param>
    /// <param name="gpuConfig">GPU hardware acceleration configuration.</param>
    public FFmpegWrapper(string? ffmpegPath = null, GpuConfiguration? gpuConfig = null)
    {
        _ffmpegPath = ffmpegPath ?? LocateFFmpeg();
        _gpuConfig = gpuConfig ?? new GpuConfiguration { Enabled = false };
    }

    /// <summary>Returns the resolved ffmpeg.exe path (may be just "ffmpeg.exe" if not found on disk).</summary>
    public string FindFfmpegPath() => _ffmpegPath;

    /// <summary>Whether GPU hardware acceleration is enabled.</summary>
    public bool IsGpuAccelerationEnabled => _gpuConfig.Enabled;

    /// <summary>Returns the GPU configuration.</summary>
    public GpuConfiguration GpuConfig => _gpuConfig;

    /// <summary>Gets the NVENC encoder name for a given video codec, or the software encoder fallback.</summary>
    public string GetEncoder(string codec)
    {
        if (!_gpuConfig.Enabled) return codec == "H.265/HEVC" ? "libx265" : "libx264";
        return codec == "H.265/HEVC" ? _gpuConfig.Encoder.H265 : _gpuConfig.Encoder.H264;
    }

    /// <summary>Builds FFmpeg arguments for hardware-accelerated decoding using CUDA.</summary>
    public string GetHardwareDecodeArgs(string inputPath)
    {
        if (!_gpuConfig.Enabled) return $"-i \"{inputPath}\"";
        return $"-hwaccel {_gpuConfig.DecodeParams.HwAccel} -hwaccel_output_format {_gpuConfig.DecodeParams.OutputFormat} -i \"{inputPath}\"";
    }

    /// <summary>Builds NVENC encoder arguments with configured quality parameters.</summary>
    public string GetNvencVideoArgs(string encoderName)
    {
        if (!_gpuConfig.Enabled) return string.Empty;
        var p = _gpuConfig.NvencParams;
        return $"-c:v {encoderName} -preset {p.Preset} -tune {p.Tune} -rc vbr -cq {p.Quality} -multipass {p.MultiPass} -pix_fmt {p.PixFmt}";
    }

    /// <summary>Merges a video and audio stream into a single output file. Uses GPU acceleration if configured.</summary>
    public async Task MergeStreamsAsync(
        string videoPath, string audioPath, string outputPath,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var args = $"-i \"{videoPath}\" -i \"{audioPath}\" -c:v copy -c:a aac -y \"{outputPath}\"";
        await RunFFmpeg(args, progress, ct);
    }

    /// <summary>Converts a media file to MP4 format (stream copy, no re-encode).</summary>
    public async Task ConvertToMp4Async(
        string inputPath, string outputPath,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var args = $"-i \"{inputPath}\" -c copy -y \"{outputPath}\"";
        await RunFFmpeg(args, progress, ct);
    }

    /// <summary>Concatenates a list of media chunks into a single output file using the concat demuxer.</summary>
    public async Task ConcatChunksAsync(
        IReadOnlyList<string> chunkFiles, string outputPath,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var listPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllLinesAsync(listPath, chunkFiles.Select(f => $"file '{f.Replace("'", "'\\''")}'"), ct);
            var args = $"-f concat -safe 0 -i \"{listPath}\" -c copy -y \"{outputPath}\"";
            await RunFFmpeg(args, progress, ct);
        }
        finally
        {
            if (File.Exists(listPath)) File.Delete(listPath);
        }
    }

    /// <summary>Converts a media file with GPU-accelerated encoding (NVENC).</summary>
    public async Task ConvertWithGpuAsync(
        string inputPath, string outputPath, string targetCodec,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var encoder = GetEncoder(targetCodec);
        var nvencArgs = GetNvencVideoArgs(encoder);
        var input = GetHardwareDecodeArgs(inputPath);
        var args = $"{input} {nvencArgs} -c:a aac -y \"{outputPath}\"";
        await RunFFmpeg(args, progress, ct);
    }

    /// <summary>Converts a media file to a specific format with GPU-accelerated encoding.</summary>
    public async Task ConvertWithGpuFullAsync(
        string inputPath, string outputPath,
        string videoEncoder, string videoArgs,
        string audioCodec, string? audioArgs,
        string? videoFilter,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var input = GetHardwareDecodeArgs(inputPath);
        var sb = new System.Text.StringBuilder(input);
        sb.Append($" {videoArgs}");
        if (!string.IsNullOrEmpty(videoFilter)) sb.Append($" -vf \"{videoFilter}\"");
        sb.Append(string.IsNullOrEmpty(audioArgs) ? $" -c:a {audioCodec}" : $" {audioArgs}");
        sb.Append($" -y \"{outputPath}\"");
        await RunFFmpeg(sb.ToString(), progress, ct);
    }

    private async Task RunFFmpeg(
        string arguments, IProgress<DownloadProgress>? progress,
        CancellationToken ct)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            }
        };

        process.Start();

        while (!process.StandardError.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await process.StandardError.ReadLineAsync(ct);
            if (line is null) break;

            var time = ParseProgressTime(line);
            if (time.HasValue)
            {
                progress?.Report(new DownloadProgress
                {
                    CurrentOperation = $"Processing media... ({time.Value:F1}s)"
                });
            }
        }

        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
            throw new DownloadFailedException($"FFmpeg exited with code {process.ExitCode}");
    }

    private static double? ParseProgressTime(string line)
    {
        if (!line.Contains("time=")) return null;

        try
        {
            var timeStr = line.Split("time=")[1].Split(' ')[0];
            var parts = timeStr.Split(':');
            if (parts.Length == 3 &&
                double.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var h) &&
                double.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) &&
                double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
            {
                return h * 3600 + m * 60 + s;
            }
        }
        catch { }

        return null;
    }

    private static string LocateFFmpeg()
    {
        var candidates = new[]
        {
            "ffmpeg.exe",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "ffmpeg.exe")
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
                Arguments = "ffmpeg",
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

        return "ffmpeg.exe";
    }

    /// <summary>Downloads FFmpeg from the official builds repository if not found locally.</summary>
    public static async Task<string?> TryAutoDownloadAsync(string? targetDir = null)
    {
        targetDir ??= AppDomain.CurrentDomain.BaseDirectory;
        var ffmpegPath = Path.Combine(targetDir, "ffmpeg.exe");
        if (File.Exists(ffmpegPath))
            return ffmpegPath;

        var zipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        var zipPath = Path.Combine(Path.GetTempPath(), $"ffmpeg_{Guid.NewGuid():N}.zip");

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            var response = await client.GetAsync(zipUrl);
            response.EnsureSuccessStatusCode();

            await using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write);
            await response.Content.CopyToAsync(fs);
            await fs.FlushAsync();

            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.Entries.FirstOrDefault(e =>
                e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase) &&
                !e.FullName.Contains("_fwlink"));

            if (entry is null)
            {
                foreach (var e in archive.Entries)
                {
                    if (e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entry = e;
                        break;
                    }
                }
            }

            if (entry is not null)
            {
                if (!Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);
                entry.ExtractToFile(ffmpegPath, overwrite: true);
                return ffmpegPath;
            }
        }
        catch
        {
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); }
            catch { }
        }

        return null;
    }
}
