using VideoDownloader.Infrastructure.MediaEngine;
using VideoDownloader.Infrastructure.Providers.HLSProvider;

namespace VideoDownloader.Tests;

public class HLSProviderTests
{
    private readonly HLSProvider _provider = new(new FFmpegWrapper());

    [Theory]
    [InlineData("https://example.com/stream.m3u8")]
    [InlineData("https://example.com/hls/playlist.m3u8")]
    public void CanHandle_M3u8Urls_ReturnsTrue(string url)
    {
        Assert.True(_provider.CanHandle(url));
    }

    [Theory]
    [InlineData("https://example.com/video.mp4")]
    [InlineData("https://example.com/stream.m3u")]
    [InlineData("not-a-url")]
    [InlineData("")]
    public void CanHandle_NonM3u8Urls_ReturnsFalse(string url)
    {
        Assert.False(_provider.CanHandle(url));
    }

    [Theory]
    [InlineData("#EXTM3U\n#EXTINF:5,\nchunk1.ts\nchunk2.ts\nchunk3.ts", 3)]
    [InlineData("#EXTM3U\n#EXT-X-TARGETDURATION:10\nchunk1.ts\nchunk2.ts", 2)]
    [InlineData("#EXTM3U\n", 0)]
    public void CountChunks_ParsesCorrectly(string playlist, int expectedCount)
    {
        var method = typeof(HLSProvider).Assembly.GetTypes()
            .Where(t => t.Name == "HLSProvider")
            .Select(t => t.GetMethod("CountChunks",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            .First();

        var result = method!.Invoke(null, [playlist]);

        Assert.Equal(expectedCount, result);
    }

    [Theory]
    [InlineData("#EXTM3U\n#EXT-X-TARGETDURATION:10\nchunk1.ts", 10)]
    [InlineData("#EXTM3U\n#EXT-X-TARGETDURATION:5\nchunk1.ts", 5)]
    [InlineData("#EXTM3U\nchunk1.ts", 10)]
    public void ParseTargetDuration_ReturnsCorrectValue(string playlist, double expected)
    {
        var method = typeof(HLSProvider).Assembly.GetTypes()
            .Where(t => t.Name == "HLSProvider")
            .Select(t => t.GetMethod("ParseTargetDuration",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            .First();

        var result = method!.Invoke(null, [playlist]);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void ParseChunkUrls_RelativeUrls_ResolvesAgainstBase()
    {
        var method = typeof(HLSProvider).Assembly.GetTypes()
            .Where(t => t.Name == "HLSProvider")
            .Select(t => t.GetMethod("ParseChunkUrls",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            .First();

        var content = "#EXTM3U\nchunk1.ts\nchunk2.ts";
        var baseUrl = "https://example.com/hls/";

        var result = (System.Collections.Generic.List<string>)method!.Invoke(null, [content, baseUrl])!;

        Assert.Equal(2, result.Count);
        Assert.Equal("https://example.com/hls/chunk1.ts", result[0]);
        Assert.Equal("https://example.com/hls/chunk2.ts", result[1]);
    }

    [Fact]
    public void ParseChunkUrls_AbsoluteUrls_KeepsUnchanged()
    {
        var method = typeof(HLSProvider).Assembly.GetTypes()
            .Where(t => t.Name == "HLSProvider")
            .Select(t => t.GetMethod("ParseChunkUrls",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            .First();

        var content = "#EXTM3U\nhttps://cdn.example.com/chunk1.ts\nhttps://cdn.example.com/chunk2.ts";
        var baseUrl = "https://example.com/hls/";

        var result = (System.Collections.Generic.List<string>)method!.Invoke(null, [content, baseUrl])!;

        Assert.Equal(2, result.Count);
        Assert.Equal("https://cdn.example.com/chunk1.ts", result[0]);
        Assert.Equal("https://cdn.example.com/chunk2.ts", result[1]);
    }
}
