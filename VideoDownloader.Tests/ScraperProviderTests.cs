using System.Text.RegularExpressions;
using VideoDownloader.Infrastructure.Providers.ScraperProvider;

namespace VideoDownloader.Tests;

public class ScraperProviderTests
{
    private readonly ScraperProvider _provider = new();

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", false)]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", false)]
    [InlineData("https://example.com/video.m3u8", false)]
    [InlineData("https://example.com/video.mp4", false)]
    [InlineData("https://example.com/video.mkv", false)]
    [InlineData("https://example.com/video.mp3", false)]
    [InlineData("https://example.com/page.html", true)]
    [InlineData("https://news.site.com/article/123", true)]
    [InlineData("not-a-url", false)]
    [InlineData("", false)]
    public void CanHandle_ReturnsExpected(string url, bool expected)
    {
        var result = _provider.CanHandle(url);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(@"<source src=""https://example.com/stream.mp4"" type=""video/mp4"">")]
    [InlineData(@"<source src='https://example.com/stream.mp4' type='video/mp4'>")]
    public void VideoSourceRegex_MatchesSourceTags(string html)
    {
        var regex = new Regex(@"<source[^>]*?src\s*=\s*""([^""]+)""|<source[^>]*?src\s*=\s*'([^']+)'", RegexOptions.IgnoreCase);
        var matches = regex.Matches(html);
        Assert.True(matches.Count > 0, $"Regex failed to match: {html}");
    }

    [Theory]
    [InlineData(@"<video src=""https://example.com/video.mp4""></video>")]
    [InlineData(@"<video src='https://example.com/video.mp4'></video>")]
    public void VideoSrcRegex_MatchesVideoTags(string html)
    {
        var regex = new Regex(@"<video[^>]*?src\s*=\s*""([^""]+)""|<video[^>]*?src\s*=\s*'([^']+)'", RegexOptions.IgnoreCase);
        var matches = regex.Matches(html);
        Assert.True(matches.Count > 0, $"Regex failed to match: {html}");
    }

    [Theory]
    [InlineData(@"<a href=""https://example.com/video.mp4"">Download</a>")]
    [InlineData(@"<a href='https://example.com/video.mp4'>Download</a>")]
    public void AnchorVideoRegex_MatchesAnchorLinks(string html)
    {
        var regex = new Regex(
            @"<a\s+[^>]*href\s*=\s*""([^""]+\.(mp4|mkv|webm|avi|mov|flv|wmv|mp3|aac|m4a))""[^>]*>([^<]*)</a>|" +
            @"<a\s+[^>]*href\s*=\s*'([^']+\.(mp4|mkv|webm|avi|mov|flv|wmv|mp3|aac|m4a))'[^>]*>([^<]*)</a>",
            RegexOptions.IgnoreCase);
        var matches = regex.Matches(html);
        Assert.True(matches.Count > 0, $"Regex failed to match: {html}");
    }

    [Theory]
    [InlineData(@"<meta property=""og:video"" content=""https://example.com/video.mp4"">")]
    [InlineData(@"<meta property='og:video' content='https://example.com/video.mp4'>")]
    public void OgVideoRegex_MatchesMetaTags(string html)
    {
        var regex = new Regex(
            @"<meta\s+[^>]*property\s*=\s*""og:video""[^>]*content\s*=\s*""([^""]+)""|" +
            @"<meta\s+[^>]*property\s*=\s*'og:video'[^>]*content\s*=\s*'([^']+)'",
            RegexOptions.IgnoreCase);
        var matches = regex.Matches(html);
        Assert.True(matches.Count > 0, $"Regex failed to match: {html}");
    }

    [Theory]
    [InlineData(@"<title>My Video Title</title>", "My Video Title")]
    [InlineData(@"<title>  Spaced Title  </title>", "Spaced Title")]
    public void TitleRegex_ExtractsTitle(string html, string expected)
    {
        var regex = new Regex(@"<title[^>]*>([^<]+)</title>", RegexOptions.IgnoreCase);
        var match = regex.Match(html);
        Assert.True(match.Success);
        Assert.Equal(expected, match.Groups[1].Value.Trim());
    }

    [Theory]
    [InlineData(@"<meta property=""og:title"" content=""OG Title"">")]
    [InlineData(@"<meta property='og:title' content='OG Title Single'>")]
    public void OgTitleRegex_MatchesMetaTags(string html)
    {
        var regex = new Regex(
            @"<meta\s+[^>]*property\s*=\s*""og:title""[^>]*content\s*=\s*""([^""]+)""|" +
            @"<meta\s+[^>]*property\s*=\s*'og:title'[^>]*content\s*=\s*'([^']+)'",
            RegexOptions.IgnoreCase);
        var matches = regex.Matches(html);
        Assert.True(matches.Count > 0, $"Regex failed to match: {html}");
    }

    [Theory]
    [InlineData("https://example.com/video.mp4", "mp4")]
    [InlineData("https://example.com/path/video.MKV", "mkv")]
    [InlineData("https://example.com/audio.mp3?query=1", "mp3")]
    public void GetContainer_ReturnsExtension(string url, string expected)
    {
        Assert.Equal(expected, GetContainerTest(url));
    }

    [Theory]
    [InlineData("https://example.com/audio.mp3", true)]
    [InlineData("https://example.com/audio.aac", true)]
    [InlineData("https://example.com/video.mp4", false)]
    [InlineData("https://example.com/video.mkv", false)]
    public void IsAudio_ReturnsExpected(string url, bool expected)
    {
        Assert.Equal(expected, IsAudioTest(url));
    }

    [Theory]
    [InlineData("/relative/path/video.mp4", "https://example.com/base/", "https://example.com/relative/path/video.mp4")]
    [InlineData("https://absolute.com/video.mp4", "https://example.com/", "https://absolute.com/video.mp4")]
    public void ResolveUrl_ReturnsExpected(string src, string baseUrl, string expected)
    {
        Assert.Equal(expected, ResolveUrlTest(src, baseUrl));
    }

    // Duplicate private helpers from ScraperProvider for test access
    private static string GetContainerTest(string url) =>
        Path.GetExtension(new Uri(url).AbsolutePath).TrimStart('.').ToLowerInvariant();

    private static bool IsAudioTest(string url) =>
        Path.GetExtension(new Uri(url).AbsolutePath) is ".mp3" or ".aac" or ".m4a" or ".wav" or ".flac" or ".ogg";

    private static string ResolveUrlTest(string src, string baseUrl)
    {
        if (src.StartsWith("http://") || src.StartsWith("https://"))
            return src;
        var baseUri = new Uri(baseUrl);
        return new Uri(baseUri, src).AbsoluteUri;
    }
}
