using VideoDownloader.Infrastructure.Providers.YouTube;

namespace VideoDownloader.Tests;

public class YouTubeProviderTests
{
    private readonly YouTubeProvider _provider = new(new Infrastructure.MediaEngine.FFmpegWrapper());

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", true)]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", true)]
    [InlineData("https://www.youtube.com/watch?v=abc123&list=PLxyz", true)]
    [InlineData("https://youtube.com/watch?v=abc123", true)]
    [InlineData("https://www.youtu.be/abc123", true)]
    [InlineData("https://example.com/video.mp4", false)]
    [InlineData("https://vimeo.com/12345", false)]
    [InlineData("", false)]
    public void CanHandle_ReturnsExpected(string url, bool expected)
    {
        var result = _provider.CanHandle(url);
        Assert.Equal(expected, result);
    }
}
