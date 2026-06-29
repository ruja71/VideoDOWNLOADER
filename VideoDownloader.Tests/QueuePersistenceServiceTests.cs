using VideoDownloader.Application.Services;
using VideoDownloader.Core.Entities;

namespace VideoDownloader.Tests;

public class QueuePersistenceServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly QueuePersistenceService _service;

    public QueuePersistenceServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "VDQueuePersistenceTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
        _service = new QueuePersistenceService(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    [Fact]
    public void Load_WithNoFile_ReturnsEmptyList()
    {
        var result = _service.Load();

        Assert.Empty(result);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAllProperties()
    {
        var tasks = new List<DownloadTask>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Url = "https://example.com/video.mp4",
                Title = "My Video",
                OutputPath = @"C:\Downloads\video.mp4",
                Status = DownloadStatus.Paused,
                ProgressPercent = 50,
                BytesDownloaded = 1024,
                TotalBytes = 2048,
                CurrentOperation = "Halfway",
                ErrorMessage = null,
                ProviderName = "DirectLinkProvider",
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                StartedAt = new DateTime(2026, 1, 1, 0, 0, 5, DateTimeKind.Utc),
                CompletedAt = null
            },
            new()
            {
                Id = Guid.NewGuid(),
                Url = "https://youtube.com/watch?v=test",
                Title = "YouTube Vid",
                OutputPath = @"C:\Downloads\youtube.mp4",
                Status = DownloadStatus.Completed,
                ProgressPercent = 100,
                BytesDownloaded = 5000000,
                TotalBytes = 5000000,
                ProviderName = "YouTubeProvider",
                CreatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
                CompletedAt = new DateTime(2026, 1, 2, 0, 1, 0, DateTimeKind.Utc)
            }
        };

        _service.Save(tasks);
        var loaded = _service.Load();

        Assert.Equal(2, loaded.Count);
        Assert.Equal(tasks[0].Url, loaded[0].Url);
        Assert.Equal(tasks[0].Title, loaded[0].Title);
        Assert.Equal(tasks[0].Status, loaded[0].Status);
        Assert.Equal(tasks[0].ProgressPercent, loaded[0].ProgressPercent);
        Assert.Equal(tasks[0].BytesDownloaded, loaded[0].BytesDownloaded);
        Assert.Equal(tasks[0].ProviderName, loaded[0].ProviderName);
        Assert.Equal(tasks[0].CreatedAt, loaded[0].CreatedAt);
        Assert.Equal(tasks[0].StartedAt, loaded[0].StartedAt);
        Assert.Null(loaded[0].CompletedAt);
        Assert.Equal(tasks[1].Id, loaded[1].Id);
        Assert.Equal(tasks[1].Status, loaded[1].Status);
        Assert.NotNull(loaded[1].CompletedAt);
    }

    [Fact]
    public void Save_OverwritesPreviousFile()
    {
        _service.Save([new DownloadTask { Url = "first" }]);
        _service.Save([new DownloadTask { Url = "second" }]);

        var loaded = _service.Load();

        Assert.Single(loaded);
        Assert.Equal("second", loaded[0].Url);
    }

    [Fact]
    public void Load_WithCorruptedFile_ReturnsEmpty()
    {
        var filePath = Path.Combine(_tempDir, "queue.json");
        File.WriteAllText(filePath, "not valid json");

        var result = _service.Load();

        Assert.Empty(result);
    }
}
