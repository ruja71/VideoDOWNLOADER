namespace VideoDownloader.Core.Exceptions;

/// <summary>Thrown when no registered <see cref="Interfaces.IVideoProvider"/> can handle the given URL.</summary>
public class ProviderNotFoundException : VideoDownloaderException
{
    /// <summary>The URL that could not be handled.</summary>
    public string Url { get; }

    /// <param name="url">The URL that could not be handled.</param>
    public ProviderNotFoundException(string url)
        : base($"No provider found for URL: {url}")
    {
        Url = url;
    }
}
