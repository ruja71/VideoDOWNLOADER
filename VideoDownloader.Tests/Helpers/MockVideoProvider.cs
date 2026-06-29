using System.Runtime.CompilerServices;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;

namespace VideoDownloader.Tests.Helpers;

public class MockVideoProvider : IVideoProvider
{
    private readonly string _matchPrefix;

    public MockVideoProvider(string matchPrefix)
    {
        _matchPrefix = matchPrefix;
    }

    public bool CanHandle(string url) =>
        url.Contains(_matchPrefix, StringComparison.OrdinalIgnoreCase);

    public Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        return Task.FromResult(new VideoMetadata
        {
            Url = url,
            Title = "Test Video",
            Author = "Tester",
            Duration = TimeSpan.FromSeconds(120),
            Streams =
            [
                new MediaStream
                {
                    Url = url,
                    Label = "1080p",
                    Container = "mp4",
                    Width = 1920,
                    Height = 1080
                }
            ]
        });
    }

    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        for (int i = 0; i <= 100; i += 10)
        {
            await Task.Delay(1, ct);
            progress?.Report(new DownloadProgress { Percent = i, CurrentOperation = $"Progress {i}%" });
            yield return new DownloadProgress { Percent = i, BytesDownloaded = i };
        }
    }
}
