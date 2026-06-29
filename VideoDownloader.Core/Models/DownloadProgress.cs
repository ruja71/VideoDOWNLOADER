namespace VideoDownloader.Core.Models;

/// <summary>Progress snapshot reported during a download operation.</summary>
public class DownloadProgress
{
    /// <summary>Completion percentage (0–100).</summary>
    public double Percent { get; init; }

    /// <summary>Bytes downloaded so far.</summary>
    public long BytesDownloaded { get; init; }

    /// <summary>Total bytes expected (null if unknown).</summary>
    public long? TotalBytes { get; init; }

    /// <summary>Current download speed in bytes per second.</summary>
    public double? SpeedBytesPerSecond { get; init; }

    /// <summary>Description of the current stage (e.g. "Merging chunks...").</summary>
    public string? CurrentOperation { get; init; }
}
