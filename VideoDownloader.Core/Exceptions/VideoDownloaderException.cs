namespace VideoDownloader.Core.Exceptions;

/// <summary>Base exception for all VideoDownloader-specific errors.</summary>
public abstract class VideoDownloaderException : Exception
{
    /// <param name="message">Human-readable error description.</param>
    protected VideoDownloaderException(string message) : base(message) { }

    /// <param name="message">Human-readable error description.</param>
    /// <param name="inner">The exception that caused this one, or null.</param>
    protected VideoDownloaderException(string message, Exception? inner) : base(message, inner) { }
}
