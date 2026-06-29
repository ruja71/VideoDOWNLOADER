using System.IO;
using Microsoft.Extensions.Logging;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;

namespace VideoDownloader.Application.Services;

/// <summary>Manages the download queue with concurrency limiting, per-task cancellation, pause/resume, and progress reporting.</summary>
public class DownloadManager
{
    private readonly ProviderFactory _providerFactory;
    private readonly ILogger<DownloadManager>? _logger;
    private readonly List<DownloadTask> _queue = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _taskCts = new();
    private readonly Dictionary<Guid, TaskCompletionSource<bool?>> _pauseResume = new();
    private int _currentlyDownloading;
    private int _maxConcurrentDownloads;
    private readonly object _concurrencyLock = new();
    private readonly object _dictLock = new();
    private long _downloadSpeedLimitBytesPerSecond;
    private static readonly byte[] CopyBuffer = new byte[81920];

    /// <summary>Maximum number of downloads that can run simultaneously.</summary>
    public int MaxConcurrentDownloads
    {
        get { lock (_concurrencyLock) return _maxConcurrentDownloads; }
        set { lock (_concurrencyLock) _maxConcurrentDownloads = Math.Max(1, value); }
    }

    /// <summary>Download speed limit in bytes per second (0 = unlimited).</summary>
    public long DownloadSpeedLimitBytesPerSecond
    {
        get => _downloadSpeedLimitBytesPerSecond;
        set => _downloadSpeedLimitBytesPerSecond = Math.Max(0, value);
    }

    /// <summary>Snapshot of the current download queue.</summary>
    public IReadOnlyList<DownloadTask> Queue => _queue.AsReadOnly();

    /// <summary>Number of tasks waiting to start.</summary>
    public int PendingCount => _queue.Count(t => t.Status == DownloadStatus.Pending);

    /// <summary>Number of tasks currently downloading.</summary>
    public int RunningCount => _queue.Count(t => t.Status == DownloadStatus.Running);

    /// <summary>Raised when a new task is added to the queue.</summary>
    public event Action<DownloadTask>? TaskAdded;

    /// <summary>Raised when a task's progress changes.</summary>
    public event Action<DownloadTask>? TaskProgress;

    /// <summary>Progress reporter created on the UI thread. Captures UI SynchronizationContext for automatic dispatching.</summary>
    public IProgress<DownloadProgress>? ProgressReporter;

    /// <summary>Raised when a task completes, fails, or is cancelled.</summary>
    public event Action<DownloadTask>? TaskCompleted;

    /// <summary>Called after a successful download to perform post-processing (e.g. format conversion).</summary>
    public Func<DownloadTask, Task>? PostDownloadAction;

    /// <param name="providerFactory">Resolves providers by URL.</param>
    /// <param name="logger">Optional logger.</param>
    /// <param name="maxConcurrentDownloads">Max simultaneous downloads (default 3).</param>
    public DownloadManager(
        ProviderFactory providerFactory,
        ILogger<DownloadManager>? logger = null,
        int maxConcurrentDownloads = 3)
    {
        _providerFactory = providerFactory;
        _logger = logger;
        _maxConcurrentDownloads = maxConcurrentDownloads;
    }

    private async Task WaitForSlotAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            lock (_concurrencyLock)
            {
                if (_currentlyDownloading < _maxConcurrentDownloads)
                {
                    _currentlyDownloading++;
                    return;
                }
            }
            await Task.Delay(200, ct);
        }
    }

    private void ReleaseSlot()
    {
        lock (_concurrencyLock)
        {
            _currentlyDownloading--;
        }
    }

    /// <summary>Adds a persisted task back into the queue (without URL validation or re-enqueue).</summary>
    public void AddExistingTask(DownloadTask task)
    {
        lock (_queue)
        {
            if (!_queue.Any(t => t.Id == task.Id))
                _queue.Add(task);
        }
        lock (_dictLock)
        {
            if (!_taskCts.ContainsKey(task.Id))
                _taskCts[task.Id] = new CancellationTokenSource();
        }
    }

    /// <summary>Adds a new download task to the queue.</summary>
    public DownloadTask Enqueue(string url, string outputDir, string? title = null)
    {
        var task = new DownloadTask
        {
            Url = url,
            Title = title,
            OutputPath = Path.Combine(outputDir, SanitizeFileName(url, title))
        };

        lock (_queue)
        {
            _queue.Add(task);
        }

        lock (_dictLock)
        {
            _taskCts[task.Id] = new CancellationTokenSource();
        }
        TaskAdded?.Invoke(task);
        return task;
    }

    /// <summary>Adds a task with a pre-selected stream URL (quality selection).</summary>
    public DownloadTask EnqueueWithStream(string url, string outputDir, string streamUrl, string streamLabel, string? title = null)
    {
        var task = Enqueue(url, outputDir, title);
        task.SelectedStreamUrl = streamUrl;
        task.SelectedStreamLabel = streamLabel;
        return task;
    }

    /// <summary>Gets a task by its ID, or null if not found.</summary>
    public DownloadTask? GetTask(Guid id)
    {
        lock (_queue)
        {
            return _queue.FirstOrDefault(t => t.Id == id);
        }
    }

    /// <summary>Cancels a running or pending task.</summary>
    public bool CancelTask(Guid id)
    {
        CancellationTokenSource? cts;
        lock (_dictLock)
        {
            _taskCts.TryGetValue(id, out cts);
        }
        if (cts is not null)
        {
            cts.Cancel();
            return true;
        }
        return false;
    }

    /// <summary>Cancels every task in the queue.</summary>
    public void CancelAll()
    {
        List<CancellationTokenSource> snapshots;
        lock (_dictLock)
        {
            snapshots = _taskCts.Values.ToList();
        }
        foreach (var cts in snapshots)
            cts.Cancel();
    }

    /// <summary>Pauses a running task.</summary>
    public bool PauseTask(Guid id)
    {
        DownloadTask? task;
        lock (_dictLock)
        {
            if (_pauseResume.ContainsKey(id))
                return false;

            var tcs = new TaskCompletionSource<bool?>();
            _pauseResume[id] = tcs;
        }
        lock (_queue)
        {
            task = _queue.FirstOrDefault(t => t.Id == id);
            if (task is not null)
                task.Status = DownloadStatus.Paused;
        }
        if (task is not null)
            TaskProgress?.Invoke(task);
        return true;
    }

    /// <summary>Resumes a paused task.</summary>
    public bool ResumeTask(Guid id)
    {
        DownloadTask? task;
        TaskCompletionSource<bool?>? tcs;
        lock (_dictLock)
        {
            _pauseResume.TryGetValue(id, out tcs);
            if (tcs is not null)
                _pauseResume.Remove(id);
        }
        if (tcs is not null)
        {
            tcs.TrySetResult(null);
            lock (_queue)
            {
                task = _queue.FirstOrDefault(t => t.Id == id);
                if (task is not null)
                    task.Status = DownloadStatus.Running;
            }
            if (task is not null)
                TaskProgress?.Invoke(task);
            return true;
        }
        return false;
    }

    /// <summary>Removes a completed/failed/cancelled task from the queue.</summary>
    public bool RemoveTask(Guid id)
    {
        lock (_queue)
        {
            var task = _queue.FirstOrDefault(t => t.Id == id);
            if (task is null) return false;
            if (task.Status is DownloadStatus.Running or DownloadStatus.Pending)
                return false;

            _queue.Remove(task);
        }
        lock (_dictLock)
        {
            _taskCts.Remove(id);
            _pauseResume.Remove(id);
        }
        return true;
    }

    /// <summary>Removes all completed, failed, and cancelled tasks from the queue.</summary>
    public void ClearCompleted()
    {
        List<DownloadTask> completed;
        lock (_queue)
        {
            completed = _queue
                .Where(t => t.Status is DownloadStatus.Completed or DownloadStatus.Failed or DownloadStatus.Cancelled)
                .ToList();

            foreach (var t in completed)
                _queue.Remove(t);
        }
        lock (_dictLock)
        {
            foreach (var t in completed)
            {
                _taskCts.Remove(t.Id);
                _pauseResume.Remove(t.Id);
            }
        }
    }

    /// <summary>Processes a single task through the concurrency gate.</summary>
    public async Task ProcessAsync(DownloadTask task, IProgress<DownloadProgress>? progress = null)
    {
        CancellationToken ct;
        lock (_dictLock)
        {
            ct = _taskCts.TryGetValue(task.Id, out var cts) ? cts.Token : CancellationToken.None;
        }
        await WaitForSlotAsync(ct);
        try
        {
            await ProcessInternalAsync(task, progress);
        }
        finally
        {
            ReleaseSlot();
        }
    }

    /// <summary>Processes all pending tasks concurrently (respects MaxConcurrentDownloads).</summary>
    public async Task ProcessAllAsync(CancellationToken globalCt = default)
    {
        List<DownloadTask> pending;
        lock (_queue)
        {
            pending = _queue.Where(t => t.Status == DownloadStatus.Pending).ToList();
        }

        var tasks = pending.Select(task => ProcessAsync(task));
        await Task.WhenAll(tasks);
    }

    /// <summary>Enqueues and processes a task, waiting for it to complete.</summary>
    public async Task<DownloadResult> ProcessAndWaitAsync(DownloadTask task, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<DownloadResult>();
        void Handler(DownloadTask t)
        {
            if (t.Id == task.Id)
            {
                TaskCompleted -= Handler;
                tcs.TrySetResult(new DownloadResult
                {
                    Success = t.Status == DownloadStatus.Completed,
                    OutputPath = t.OutputPath,
                    ErrorMessage = t.ErrorMessage
                });
            }
        }
        TaskCompleted += Handler;

        _ = ProcessAsync(task);
        return await tcs.Task.WaitAsync(ct);
    }

    private async Task ProcessInternalAsync(DownloadTask task, IProgress<DownloadProgress>? progress = null)
    {
        CancellationToken ct;
        lock (_dictLock) { ct = _taskCts[task.Id].Token; }
        task.Status = DownloadStatus.Running;
        task.StartedAt = DateTime.UtcNow;

        try
        {
            var outputDir = Path.GetDirectoryName(task.OutputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var (provider, metadata) = await _providerFactory.GetProviderWithMetadataAsync(task.Url, ct).ConfigureAwait(false);
            task.ProviderName = provider.GetType().Name;
            task.Title ??= metadata.Title;

            var dir = Path.GetDirectoryName(task.OutputPath) ?? ".";
            var ext = metadata.Streams.FirstOrDefault()?.Container ?? "mp4";
            task.OutputPath = Path.Combine(dir, SanitizeFileName(task.Url, task.Title) + "." + ext);

            var downloadProvider = _providerFactory.GetYtDlpProvider();
            var effectiveProgress = progress ?? ProgressReporter;
            await foreach (var p in downloadProvider.DownloadAsync(task.Url, task.OutputPath, effectiveProgress, ct).ConfigureAwait(false))
            {
                CheckPauseSync(task.Id, ct);
            }

            task.Status = DownloadStatus.Completed;
            task.CompletedAt = DateTime.UtcNow;
            progress?.Report(new DownloadProgress { Percent = 100, CurrentOperation = "Completed" });

            if (!string.IsNullOrEmpty(task.ConvertToFormat) && PostDownloadAction is not null)
            {
                progress?.Report(new DownloadProgress { CurrentOperation = $"Converting to {task.ConvertToFormat}...", Percent = 100 });
                await PostDownloadAction(task).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            task.Status = DownloadStatus.Cancelled;
            task.ErrorMessage = "Download was cancelled.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Download failed for {Url}", task.Url);
            task.Status = DownloadStatus.Failed;
            task.ErrorMessage = ex.Message;
        }
        finally
        {
            lock (_dictLock)
            {
                _taskCts.Remove(task.Id);
                _pauseResume.Remove(task.Id);
            }
            TaskCompleted?.Invoke(task);
        }
    }

    private void CheckPauseSync(Guid taskId, CancellationToken ct)
    {
        TaskCompletionSource<bool?>? pauseTcs;
        lock (_dictLock) { _pauseResume.TryGetValue(taskId, out pauseTcs); }
        if (pauseTcs is not null)
            pauseTcs.Task.Wait(ct);
    }

    private static string SanitizeFileName(string url, string? title = null)
    {
        var name = title;
        if (string.IsNullOrEmpty(name))
        {
            try
            {
                var uri = new Uri(url);
                name = Path.GetFileName(uri.AbsolutePath);
            }
            catch
            {
                name = null;
            }
        }

        if (string.IsNullOrEmpty(name))
            name = $"download_{Guid.NewGuid():N}";

        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(ch => invalid.Contains(ch) ? '_' : ch));
    }
}

/// <summary>Result of a completed download operation.</summary>
public class DownloadResult
{
    /// <summary>Whether the download succeeded.</summary>
    public bool Success { get; init; }

    /// <summary>Path to the downloaded file, if successful.</summary>
    public string? OutputPath { get; init; }

    /// <summary>Error message if the download failed.</summary>
    public string? ErrorMessage { get; init; }
}
