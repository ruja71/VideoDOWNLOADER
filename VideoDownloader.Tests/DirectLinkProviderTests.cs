using VideoDownloader.Infrastructure.Providers.DirectLinkProvider;
using VideoDownloader.Core.Entities;

namespace VideoDownloader.Tests;

public class DirectLinkProviderTests
{
    private readonly DirectLinkProvider _provider = new();

    [Theory]
    [InlineData("https://example.com/video.mp4")]
    [InlineData("https://example.com/movie.mkv")]
    [InlineData("https://example.com/song.mp3")]
    [InlineData("https://example.com/clip.webm")]
    [InlineData("https://example.com/video.avi")]
    [InlineData("https://example.com/video.mov")]
    [InlineData("https://example.com/video.flv")]
    [InlineData("https://example.com/video.wmv")]
    [InlineData("https://example.com/audio.aac")]
    [InlineData("https://example.com/audio.m4a")]
    public void CanHandle_ValidExtensions_ReturnsTrue(string url)
    {
        Assert.True(_provider.CanHandle(url));
    }

    [Theory]
    [InlineData("https://youtube.com/watch?v=123")]
    [InlineData("https://example.com/page.html")]
    [InlineData("https://example.com/image.jpg")]
    [InlineData("not-a-url")]
    [InlineData("")]
    [InlineData("https://example.com/file.pdf")]
    public void CanHandle_InvalidUrls_ReturnsFalse(string url)
    {
        Assert.False(_provider.CanHandle(url));
    }

    [Fact]
    public async Task GetMetadataAsync_ReturnsCorrectMetadata()
    {
        var url = "https://example.com/videos/my_video.mp4";

        var metadata = await _provider.GetMetadataAsync(url);

        Assert.NotNull(metadata);
        Assert.Equal(url, metadata.Url);
        Assert.Equal("my_video", metadata.Title);
        Assert.Single(metadata.Streams);
    }

    [Fact]
    public async Task GetMetadataAsync_SetsContainerCorrectly()
    {
        var url = "https://example.com/audio.mp3";

        var metadata = await _provider.GetMetadataAsync(url);
        var stream = metadata.Streams[0];

        Assert.Equal("mp3", stream.Container);
        Assert.True(stream.IsAudioOnly);
        Assert.False(stream.IsVideoOnly);
    }

    [Fact]
    public async Task GetMetadataAsync_MarksVideoStreamsCorrectly()
    {
        var url = "https://example.com/video.mp4";

        var metadata = await _provider.GetMetadataAsync(url);
        var stream = metadata.Streams[0];

        Assert.False(stream.IsAudioOnly);
        Assert.True(stream.IsVideoOnly);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DownloadAsync_WithRealFile_ReportsProgress()
    {
        var tempFile = Path.GetTempFileName();
        var completedProgress = 0;
        var url = "https://test-videos.co.uk/vids/bigbuckbunny/mp4/h264/720/Big_Buck_Bunny_720_10s_1MB.mp4";

        try
        {
            await foreach (var p in _provider.DownloadAsync(url, tempFile))
            {
                completedProgress = (int)p.Percent;
            }

            Assert.Equal(100, completedProgress);
            Assert.True(new FileInfo(tempFile).Length > 0);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
