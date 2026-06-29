using System.Runtime.CompilerServices;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;

namespace VideoDownloader.Infrastructure.Providers.DirectLinkProvider;

/// <summary>Handles direct HTTP downloads for known media file extensions (.mp4, .mkv, .mp3, etc.).</summary>
public class DirectLinkProvider : IVideoProvider
{
    private static readonly HashSet<string> DirectExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".webm", ".avi", ".mov", ".flv", ".wmv", ".mp3", ".aac", ".m4a"
    };

    /// <inheritdoc />
    public bool CanHandle(string url)
    {
        var uri = TryParseUri(url);
        if (uri is null) return false;

        var ext = Path.GetExtension(uri.AbsolutePath);
        return !string.IsNullOrEmpty(ext) && DirectExtensions.Contains(ext);
    }

    /// <inheritdoc />
    public Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        var uri = new Uri(url);
        var fileName = Path.GetFileName(uri.AbsolutePath);
        var ext = Path.GetExtension(uri.AbsolutePath);
        var isAudio = new[] { ".mp3", ".aac", ".m4a" }.Contains(ext, StringComparer.OrdinalIgnoreCase);

        var stream = new MediaStream
        {
            Url = url,
            Label = fileName,
            Container = ext.TrimStart('.'),
            IsAudioOnly = isAudio,
            IsVideoOnly = !isAudio
        };

        var metadata = new VideoMetadata
        {
            Url = url,
            Title = Path.GetFileNameWithoutExtension(fileName),
            Streams = new[] { stream }
        };

        return Task.FromResult(metadata);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };

        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var dest = System.IO.File.Create(outputPath);

        var buffer = new byte[81920];
        long bytesRead = 0;
        var bufferSize = 81920;
        int read;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        while ((read = await source.ReadAsync(buffer, 0, bufferSize, ct)) > 0)
        {
            await dest.WriteAsync(buffer, 0, read, ct);
            bytesRead += read;

            if (sw.Elapsed.TotalSeconds >= 0.5)
            {
                var speed = bytesRead / sw.Elapsed.TotalSeconds;
                var percent = totalBytes.HasValue && totalBytes.Value > 0
                    ? (double)bytesRead / totalBytes.Value * 100
                    : 0;

                progress?.Report(new DownloadProgress
                {
                    Percent = percent,
                    BytesDownloaded = bytesRead,
                    TotalBytes = totalBytes,
                    SpeedBytesPerSecond = speed
                });
                sw.Restart();
            }

            yield return new DownloadProgress
            {
                Percent = totalBytes.HasValue && totalBytes.Value > 0
                    ? (double)bytesRead / totalBytes.Value * 100
                    : 0,
                BytesDownloaded = bytesRead,
                TotalBytes = totalBytes
            };
        }

        progress?.Report(new DownloadProgress
        {
            Percent = 100,
            BytesDownloaded = bytesRead,
            TotalBytes = totalBytes
        });
    }

    private static Uri? TryParseUri(string url)
    {
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return uri;
            return null;
        }
        catch
        {
            return null;
        }
    }
}
