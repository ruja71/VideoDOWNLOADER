using VideoDownloader.Application.Services;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Tests.Helpers;

namespace VideoDownloader.Tests;

public class DownloadManagerTests : IDisposable
{
    private readonly DownloadManager _manager;
    private readonly string _tempDir;
    private readonly MockVideoProvider _provider;

    public DownloadManagerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "VDDownloadManagerTests");
        Directory.CreateDirectory(_tempDir);
        _provider = new MockVideoProvider("test");
        var factory = new ProviderFactory([_provider]);
        _manager = new DownloadManager(factory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    [Fact]
    public void Enqueue_AddsTaskToQueue()
    {
        var task = _manager.Enqueue("test_url", _tempDir, "TestVideo");

        Assert.Single(_manager.Queue);
        Assert.Equal("test_url", task.Url);
        Assert.Equal("TestVideo", task.Title);
        Assert.Equal(DownloadStatus.Pending, task.Status);
    }

    [Fact]
    public void Enqueue_FiresTaskAddedEvent()
    {
        DownloadTask? added = null;
        _manager.TaskAdded += t => added = t;

        var task = _manager.Enqueue("test_url", _tempDir);

        Assert.NotNull(added);
        Assert.Equal(task.Id, added!.Id);
    }

    [Fact]
    public void Enqueue_WithoutTitle_UsesSanitizedFileName()
    {
        var task = _manager.Enqueue("http://example.com/video.mp4", _tempDir);

        Assert.Contains(_tempDir, task.OutputPath);
        Assert.Contains("video.mp4", task.OutputPath);
    }

    [Fact]
    public void PendingCount_ReturnsCorrectCount()
    {
        _manager.Enqueue("test_url_1", _tempDir);
        _manager.Enqueue("test_url_2", _tempDir);

        Assert.Equal(2, _manager.PendingCount);
    }

    [Fact]
    public void GetTask_WithValidId_ReturnsTask()
    {
        var task = _manager.Enqueue("test_url", _tempDir);

        var found = _manager.GetTask(task.Id);

        Assert.NotNull(found);
        Assert.Equal(task.Id, found!.Id);
    }

    [Fact]
    public void GetTask_WithInvalidId_ReturnsNull()
    {
        var found = _manager.GetTask(Guid.NewGuid());

        Assert.Null(found);
    }

    [Fact]
    public void CancelTask_CancelsExistingTask()
    {
        var task = _manager.Enqueue("test_url", _tempDir);

        var result = _manager.CancelTask(task.Id);

        Assert.True(result);
    }

    [Fact]
    public void CancelTask_WithInvalidId_ReturnsFalse()
    {
        var result = _manager.CancelTask(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public void CancelAll_CancelsAllTasks()
    {
        _manager.Enqueue("test_url_1", _tempDir);
        _manager.Enqueue("test_url_2", _tempDir);

        _manager.CancelAll();

        Assert.Equal(2, _manager.PendingCount);
    }

    [Fact]
    public void PauseTask_ReturnsTrue()
    {
        var task = _manager.Enqueue("test_url", _tempDir);

        var result = _manager.PauseTask(task.Id);

        Assert.True(result);
    }

    [Fact]
    public void PauseTask_Twice_ReturnsFalse()
    {
        var task = _manager.Enqueue("test_url", _tempDir);
        _manager.PauseTask(task.Id);

        var result = _manager.PauseTask(task.Id);

        Assert.False(result);
    }

    [Fact]
    public void ResumeTask_ResumesPausedTask()
    {
        var task = _manager.Enqueue("test_url", _tempDir);
        _manager.PauseTask(task.Id);

        var result = _manager.ResumeTask(task.Id);

        Assert.True(result);
    }

    [Fact]
    public void ResumeTask_WithoutPause_ReturnsFalse()
    {
        var task = _manager.Enqueue("test_url", _tempDir);

        var result = _manager.ResumeTask(task.Id);

        Assert.False(result);
    }

    [Fact]
    public void RemoveTask_WithRunningTask_ReturnsFalse()
    {
        var task = _manager.Enqueue("test_url", _tempDir);
        task.Status = DownloadStatus.Running;

        var result = _manager.RemoveTask(task.Id);

        Assert.False(result);
    }

    [Fact]
    public void RemoveTask_WithCompletedTask_ReturnsTrue()
    {
        var task = _manager.Enqueue("test_url", _tempDir);
        task.Status = DownloadStatus.Completed;

        var result = _manager.RemoveTask(task.Id);

        Assert.True(result);
    }

    [Fact]
    public void ClearCompleted_RemovesOnlyCompletedTasks()
    {
        var completed = _manager.Enqueue("done1", _tempDir);
        completed.Status = DownloadStatus.Completed;
        var failed = _manager.Enqueue("failed1", _tempDir);
        failed.Status = DownloadStatus.Failed;
        var running = _manager.Enqueue("running1", _tempDir);
        running.Status = DownloadStatus.Running;

        _manager.ClearCompleted();

        Assert.Single(_manager.Queue);
        Assert.Equal(running.Id, _manager.Queue[0].Id);
    }

    [Fact]
    public async Task ProcessAllAsync_ProcessesAllPending()
    {
        _manager.Enqueue("test_url_1", _tempDir);
        _manager.Enqueue("test_url_2", _tempDir);

        await _manager.ProcessAllAsync();

        Assert.Equal(2, _manager.Queue.Count(t => t.Status == DownloadStatus.Completed));
    }

    [Fact]
    public void MaxConcurrentDownloads_DefaultsTo3()
    {
        Assert.Equal(3, _manager.MaxConcurrentDownloads);
    }
}
