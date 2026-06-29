using System.Runtime.CompilerServices;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;
using VideoDownloader.Infrastructure.MediaEngine;

namespace VideoDownloader.Infrastructure.Providers.HLSProvider;

/// <summary>Downloads HLS (.m3u8) streaming content by fetching chunks in parallel and concatenating via FFmpeg.</summary>
public class HLSProvider : IVideoProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly FFmpegWrapper _ffmpeg;

    /// <summary>Initialises a new instance with a configured HTTP client and FFmpeg wrapper.</summary>
    public HLSProvider(FFmpegWrapper ffmpeg)
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        _ffmpeg = ffmpeg;
    }

    /// <inheritdoc />
    public bool CanHandle(string url)
    {
        return url.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        var playlistContent = await _http.GetStringAsync(url, ct);
        var chunkCount = CountChunks(playlistContent);
        var targetDuration = ParseTargetDuration(playlistContent);

        return new VideoMetadata
        {
            Url = url,
            Title = Path.GetFileNameWithoutExtension(url),
            Streams = new[]
            {
                new MediaStream
                {
                    Url = url,
                    Label = $"HLS Stream ({chunkCount} chunks)",
                    Container = "ts",
                    IsVideoOnly = false,
                    IsAudioOnly = false
                }
            }
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var baseUrl = GetBaseUrl(url);
        var playlistContent = await _http.GetStringAsync(url, ct);

        var chunkUrls = ParseChunkUrls(playlistContent, baseUrl);
        if (chunkUrls.Count == 0)
            throw new DownloadFailedException("No chunks found in the HLS playlist.");

        var tempDir = Path.Combine(Path.GetTempPath(), "VideoDownloader", Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        try
        {
            var downloadedFiles = new List<string>();
            var totalChunks = chunkUrls.Count;
            var completedChunks = 0;
            var lockObj = new object();

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = 4,
                CancellationToken = ct
            };

            yield return new DownloadProgress
            {
                CurrentOperation = $"Downloading {totalChunks} chunks...",
                Percent = 0
            };

            var chunkOrder = new Dictionary<string, int>();
            var idx = 0;

            await Parallel.ForEachAsync(chunkUrls, parallelOptions, async (chunkUrl, token) =>
            {
                int chunkIndex;
                lock (lockObj) { chunkIndex = idx++; }

                var chunkPath = Path.Combine(tempDir, $"chunk_{chunkIndex:D6}.ts");
                await DownloadChunk(chunkUrl, chunkPath, token);

                lock (lockObj)
                {
                    chunkOrder[chunkPath] = chunkIndex;
                    completedChunks++;
                    var pct = (double)completedChunks / totalChunks * 80;
                    progress?.Report(new DownloadProgress
                    {
                        Percent = pct,
                        CurrentOperation = $"Downloading chunk {completedChunks}/{totalChunks}"
                    });
                }
            });

            yield return new DownloadProgress
            {
                CurrentOperation = "Merging chunks...",
                Percent = 85
            };

            var sortedFiles = chunkOrder.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();
            await _ffmpeg.ConcatChunksAsync(sortedFiles, outputPath, progress, ct);

            yield return new DownloadProgress
            {
                CurrentOperation = "Done",
                Percent = 100
            };
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    private async Task DownloadChunk(string url, string path, CancellationToken ct)
    {
        var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var dest = File.Create(path);
        await source.CopyToAsync(dest, ct);
    }

    private static string GetBaseUrl(string url)
    {
        var uri = new Uri(url);
        var baseUri = uri.GetLeftPart(UriPartial.Path);
        return baseUri[..^uri.Segments[^1].Length];
    }

    private static int CountChunks(string content)
    {
        return content.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Count(l => !l.StartsWith('#') && !string.IsNullOrWhiteSpace(l));
    }

    private static double ParseTargetDuration(string content)
    {
        foreach (var line in content.Split('\n'))
        {
            if (line.StartsWith("#EXT-X-TARGETDURATION:"))
            {
                var val = line.Split(':')[1].Trim();
                if (double.TryParse(val, out var d)) return d;
            }
        }
        return 10;
    }

    private static List<string> ParseChunkUrls(string content, string baseUrl)
    {
        var urls = new List<string>();
        var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                continue;

            urls.Add(trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? trimmed
                : baseUrl + trimmed);
        }

        return urls;
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
