namespace VideoDownloader.Core.Entities;

/// <summary>Describes a single media stream (video, audio, or muxed).</summary>
public class MediaStream
{
    /// <summary>Direct URL to the stream.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Human-readable label (e.g. "1080p" or "128kbps").</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Container format (e.g. "mp4", "webm", "m4a").</summary>
    public string Container { get; init; } = string.Empty;

    /// <summary>Video width in pixels (null for audio-only).</summary>
    public int? Width { get; init; }

    /// <summary>Video height in pixels (null for audio-only).</summary>
    public int? Height { get; init; }

    /// <summary>Bitrate in bits per second.</summary>
    public long? Bitrate { get; init; }

    /// <summary>True if this stream contains only audio.</summary>
    public bool IsAudioOnly { get; init; }

    /// <summary>True if this stream contains only video (no audio).</summary>
    public bool IsVideoOnly { get; init; }

    /// <summary>Formatted resolution suffix e.g. " (1080p)" or empty.</summary>
    public string ResolutionLabel => Height.HasValue ? $" ({Height}p)" : "";
}
