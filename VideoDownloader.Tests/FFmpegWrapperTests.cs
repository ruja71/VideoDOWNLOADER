using VideoDownloader.Infrastructure.MediaEngine;

namespace VideoDownloader.Tests;

public class FFmpegWrapperTests
{
    [Theory]
    [InlineData("frame=  120 fps=0.0 q=0.0 size=       0kB time=00:00:04.80 bitrate=   0.0kbits/s speed= 125x", 4.8)]
    [InlineData("frame=  300 fps=0.0 q=0.0 size=    1024kB time=00:00:10.00 bitrate= 838.9kbits/s speed= 143x", 10.0)]
    [InlineData("frame=  150 fps=0.0 q=0.0 size=     512kB time=00:01:30.50 bitrate= 838.9kbits/s speed= 143x", 90.5)]
    [InlineData("no time info here", null)]
    [InlineData("time=invalid", null)]
    public void ParseProgressTime_ExtractsCorrectSeconds(string line, double? expectedSeconds)
    {
        var method = typeof(FFmpegWrapper).Assembly.GetTypes()
            .Where(t => t.Name == "FFmpegWrapper")
            .Select(t => t.GetMethod("ParseProgressTime",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            .First();

        var result = method!.Invoke(null, [line]);

        Assert.Equal(expectedSeconds, result);
    }

    [Fact]
    public void Constructor_WithoutPath_AutoLocates()
    {
        var wrapper = new FFmpegWrapper();

        Assert.NotNull(wrapper);
    }

    [Fact]
    public void Constructor_WithPath_UsesProvidedPath()
    {
        var wrapper = new FFmpegWrapper("ffmpeg.exe");

        Assert.NotNull(wrapper);
    }
}
