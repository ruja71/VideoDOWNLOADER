using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VideoDownloader.Core.Entities;

/// <summary>Represents a single download task with its current state and progress.</summary>
public class DownloadTask : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Unique identifier for the download task.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>The source URL to download from.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Display title of the video (may be null until metadata is fetched).</summary>
    public string? Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }
    private string? _title;

    /// <summary>Full output file path where the download will be saved.</summary>
    public string OutputPath
    {
        get => _outputPath;
        set => SetProperty(ref _outputPath, value);
    }
    private string _outputPath = string.Empty;

    /// <summary>Current status of the download.</summary>
    public DownloadStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
    private DownloadStatus _status = DownloadStatus.Pending;

    /// <summary>Download progress from 0 to 100.</summary>
    public double ProgressPercent
    {
        get => _progressPercent;
        set
        {
            if (_progressEverSet && value == _progressPercent) return;
            _progressEverSet = true;
            _progressPercent = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressPercent)));
        }
    }
    private double _progressPercent;
    private bool _progressEverSet;

    /// <summary>Total number of bytes downloaded so far.</summary>
    public long BytesDownloaded
    {
        get => _bytesDownloaded;
        set => SetProperty(ref _bytesDownloaded, value);
    }
    private long _bytesDownloaded;

    /// <summary>Total expected bytes, if known.</summary>
    public long? TotalBytes
    {
        get => _totalBytes;
        set => SetProperty(ref _totalBytes, value);
    }
    private long? _totalBytes;

    /// <summary>Description of the current operation (e.g. "Downloading chunk 5/20").</summary>
    public string? CurrentOperation
    {
        get => _currentOperation;
        set => SetProperty(ref _currentOperation, value);
    }
    private string? _currentOperation;

    /// <summary>Error message if the download failed.</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }
    private string? _errorMessage;

    /// <summary>Name of the provider handling this download.</summary>
    public string? ProviderName
    {
        get => _providerName;
        set => SetProperty(ref _providerName, value);
    }
    private string? _providerName;

    /// <summary>When set, downloads this specific stream URL instead of letting the provider choose.</summary>
    public string? SelectedStreamUrl { get; set; }

    /// <summary>Label of the selected stream (e.g. "1080p" or "128kbps").</summary>
    public string? SelectedStreamLabel { get; set; }

    /// <summary>Target format for post-download conversion (null or empty = original).</summary>
    public string? ConvertToFormat { get; set; }

    /// <summary>When the task was created.</summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>When the download started.</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>When the download completed or failed.</summary>
    public DateTime? CompletedAt
    {
        get => _completedAt;
        set => SetProperty(ref _completedAt, value);
    }
    private DateTime? _completedAt;

    private void SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>Possible states of a download task.</summary>
public enum DownloadStatus
{
    /// <summary>Waiting in the queue.</summary>
    Pending,
    /// <summary>Currently downloading.</summary>
    Running,
    /// <summary>Paused by the user.</summary>
    Paused,
    /// <summary>Finished successfully.</summary>
    Completed,
    /// <summary>Finished with an error.</summary>
    Failed,
    /// <summary>Was cancelled by the user.</summary>
    Cancelled
}
