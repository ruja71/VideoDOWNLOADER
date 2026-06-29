using System.Runtime.CompilerServices;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;
using YoutubeExplode;
using YoutubeExplode.Converter;
using YoutubeExplode.Videos.Streams;

namespace VideoDownloader.Infrastructure.Providers.YouTube;

/// <summary>Downloads YouTube videos using YoutubeExplode. Supports muxed streams and separate video+audio merging via FFmpeg.</summary>
public class YouTubeProvider : IVideoProvider
{
    private readonly YoutubeClient _client;
    private readonly MediaEngine.FFmpegWrapper _ffmpeg;

    /// <summary>Initialises a new YouTube provider.</summary>
    public YouTubeProvider(MediaEngine.FFmpegWrapper ffmpeg)
    {
        _client = new YoutubeClient();
        _ffmpeg = ffmpeg;
    }

    /// <inheritdoc />
    public bool CanHandle(string url)
    {
        return url.Contains("youtube.com/watch") || url.Contains("youtu.be/");
    }

    /// <inheritdoc />
    public async Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        var video = await _client.Videos.GetAsync(url, ct);
        var manifest = await _client.Videos.Streams.GetManifestAsync(url, ct);

        var streams = new List<MediaStream>();

        foreach (var s in manifest.GetMuxedStreams())
        {
            streams.Add(MapStream(s, hasAudio: true, hasVideo: true));
        }

        foreach (var s in manifest.GetVideoOnlyStreams())
        {
            streams.Add(MapStream(s, hasAudio: false, hasVideo: true));
        }

        foreach (var s in manifest.GetAudioOnlyStreams())
        {
            streams.Add(MapStream(s, hasAudio: true, hasVideo: false));
        }

        return new VideoMetadata
        {
            Url = url,
            Title = video.Title,
            Author = video.Author?.ChannelTitle,
            Duration = video.Duration,
            ThumbnailUrl = $"https://img.youtube.com/vi/{video.Id}/maxresdefault.jpg",
            Streams = streams
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var manifest = await _client.Videos.Streams.GetManifestAsync(url, ct);

        var muxedStreams = manifest.GetMuxedStreams();
        var videoOnlyStreams = manifest.GetVideoOnlyStreams();
        var audioOnlyStreams = manifest.GetAudioOnlyStreams();

        var muxed = muxedStreams.TryGetWithHighestVideoQuality();
        if (muxed is not null)
        {
            yield return new DownloadProgress { CurrentOperation = "Downloading muxed stream...", Percent = 0 };
            await DownloadSingleStream(muxed, outputPath, progress, ct);
            yield break;
        }

        var video = videoOnlyStreams
            .OrderByDescending(s => s is IVideoStreamInfo v ? v.VideoQuality.MaxHeight : 0)
            .ThenByDescending(s => s.Container == Container.Mp4 ? 1 : 0)
            .FirstOrDefault();
        var audio = audioOnlyStreams.TryGetWithHighestBitrate();

        if (video is null && audio is null)
            throw new DownloadFailedException("No available streams for this video.");

        var tempDir = Path.Combine(Path.GetTempPath(), "VideoDownloader", Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        try
        {
            string? videoPath = null;
            string? audioPath = null;

            if (video is not null)
            {
                videoPath = Path.Combine(tempDir, $"video.{video.Container.Name}");
                yield return new DownloadProgress { CurrentOperation = "Downloading video stream...", Percent = 0 };
                await DownloadSingleStream(video, videoPath, progress, ct);
            }

            if (audio is not null)
            {
                audioPath = Path.Combine(tempDir, $"audio.{audio.Container.Name}");
                yield return new DownloadProgress { CurrentOperation = "Downloading audio stream...", Percent = 50 };
                await DownloadSingleStream(audio, audioPath, progress, ct);
            }

            yield return new DownloadProgress { CurrentOperation = "Merging audio and video...", Percent = 80 };

            if (videoPath is not null && audioPath is not null)
            {
                await _ffmpeg.MergeStreamsAsync(videoPath, audioPath, outputPath,
                    new Progress<DownloadProgress>(p => progress?.Report(p)), ct);
            }
            else if (videoPath is not null)
            {
                File.Move(videoPath, outputPath);
            }
            else if (audioPath is not null)
            {
                File.Move(audioPath, outputPath);
            }

            yield return new DownloadProgress { CurrentOperation = "Done", Percent = 100 };
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    private async Task DownloadSingleStream(
        IStreamInfo streamInfo, string outputPath,
        IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        var progressWrapper = new Progress<double>(p =>
        {
            progress?.Report(new DownloadProgress { Percent = p * 100 });
        });

        await _client.Videos.Streams.DownloadAsync(streamInfo, outputPath, progressWrapper, ct);
    }

    private static MediaStream MapStream(IStreamInfo s, bool hasAudio, bool hasVideo)
    {
        var label = s switch
        {
            IVideoStreamInfo v => $"{v.VideoQuality.Label} ({v.VideoResolution.Width}x{v.VideoResolution.Height})",
            IAudioStreamInfo a => $"{a.Bitrate.KiloBitsPerSecond}kbps",
            _ => s.Container.Name
        };

        int? width = null, height = null;
        if (s is IVideoStreamInfo vInfo)
        {
            width = vInfo.VideoResolution.Width;
            height = vInfo.VideoResolution.Height;
        }

        return new MediaStream
        {
            Url = s.Url,
            Label = label,
            Container = s.Container.Name,
            Width = width,
            Height = height,
            Bitrate = s.Bitrate.BitsPerSecond,
            IsAudioOnly = hasAudio && !hasVideo,
            IsVideoOnly = hasVideo && !hasAudio
        };
    }
}
