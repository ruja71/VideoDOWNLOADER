namespace VideoDownloader.Core.Interfaces;

using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Models;

/// <summary>Defines a provider capable of handling specific video download scenarios.</summary>
public interface IVideoProvider
{
    /// <summary>Determines whether this provider can handle the given URL.</summary>
    bool CanHandle(string url);

    /// <summary>Fetches metadata (title, streams, duration) for the video at the given URL.</summary>
    Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default);

    /// <summary>Downloads the video and yields progress updates as an async stream.</summary>
    IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default);
}
