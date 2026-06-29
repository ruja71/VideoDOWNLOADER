namespace VideoDownloader.Core.Entities;

/// <summary>Metadata about a video, returned by a provider after URL analysis.</summary>
public class VideoMetadata
{
    /// <summary>The source URL.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Video title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Channel or author name, when available.</summary>
    public string? Author { get; init; }

    /// <summary>Total duration of the video.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>URL to the video thumbnail image, if available.</summary>
    public string? ThumbnailUrl { get; init; }

    /// <summary>Available media streams (different qualities, audio-only, etc.).</summary>
    public IReadOnlyList<MediaStream> Streams { get; init; } = Array.Empty<MediaStream>();
}
