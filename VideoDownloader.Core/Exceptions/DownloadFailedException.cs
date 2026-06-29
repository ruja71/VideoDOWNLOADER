namespace VideoDownloader.Core.Exceptions;

/// <summary>Thrown when a download operation fails unexpectedly.</summary>
public class DownloadFailedException : VideoDownloaderException
{
    /// <param name="message">Human-readable error description.</param>
    /// <param name="inner">Optional inner exception.</param>
    public DownloadFailedException(string message, Exception? inner = null)
        : base(message, inner) { }
}
