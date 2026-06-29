using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Web;
using VideoDownloader.Core.Entities;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Models;

namespace VideoDownloader.Infrastructure.Providers.ScraperProvider;

public partial class ScraperProvider : IVideoProvider, IDisposable
{
    private readonly HttpClient _http;
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".webm", ".avi", ".mov", ".flv", ".wmv", ".mp3", ".aac", ".m4a", ".ts", ".m3u8"
    };

    public ScraperProvider()
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    public bool CanHandle(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        var ext = Path.GetExtension(uri.AbsolutePath);
        if (!string.IsNullOrEmpty(ext) && VideoExtensions.Contains(ext))
            return false;

        var host = uri.Host.ToLowerInvariant();
        if (host.Contains("youtube") || host.Contains("youtu.be") || host.Contains("m3u8"))
            return false;

        return uri.Scheme is "http" or "https";
    }

    public async Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        var html = await FetchHtmlAsync(url, ct);
        var videoUrls = ExtractVideoUrls(html, url);

        if (videoUrls.Count == 0)
            throw new InvalidOperationException("No video found on the page.");

        var streams = videoUrls.Select((v, i) => new MediaStream
        {
            Url = v.Url,
            Label = v.Label ?? $"Stream {i + 1}",
            Container = GetContainer(v.Url),
            IsAudioOnly = IsAudio(v.Url),
            IsVideoOnly = !IsAudio(v.Url)
        }).ToArray();

        var title = ExtractTitle(html) ?? Path.GetFileName(new Uri(url).AbsolutePath) ?? "Scraped Video";

        return new VideoMetadata
        {
            Url = url,
            Title = title,
            Streams = streams
        };
    }

    public async IAsyncEnumerable<DownloadProgress> DownloadAsync(
        string url, string outputPath, IProgress<DownloadProgress>? progress = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var metadata = await GetMetadataAsync(url, ct);
        var firstStream = metadata.Streams.FirstOrDefault();
        if (firstStream is null)
            throw new InvalidOperationException("No video stream found to download.");

        _http.Timeout = TimeSpan.FromMinutes(30);
        using var response = await _http.GetAsync(firstStream.Url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var dest = System.IO.File.Create(outputPath);

        var buffer = new byte[81920];
        long bytesRead = 0;
        int read;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
        {
            await dest.WriteAsync(buffer, 0, read, ct);
            bytesRead += read;

            if (sw.Elapsed.TotalSeconds >= 0.5)
            {
                var percent = totalBytes.HasValue && totalBytes.Value > 0
                    ? (double)bytesRead / totalBytes.Value * 100
                    : 0;

                progress?.Report(new DownloadProgress
                {
                    Percent = percent,
                    BytesDownloaded = bytesRead,
                    TotalBytes = totalBytes,
                    SpeedBytesPerSecond = bytesRead / sw.Elapsed.TotalSeconds
                });
                sw.Restart();
            }

            yield return new DownloadProgress
            {
                Percent = totalBytes.HasValue && totalBytes.Value > 0
                    ? (double)bytesRead / totalBytes.Value * 100
                    : 0,
                BytesDownloaded = bytesRead,
                TotalBytes = totalBytes
            };
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<string> FetchHtmlAsync(string url, CancellationToken ct)
    {
        var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    private static List<(string Url, string? Label)> ExtractVideoUrls(string html, string baseUrl)
    {
        var urls = new List<(string, string?)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in VideoSourceRegex().Matches(html))
        {
            var src = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            if (!string.IsNullOrEmpty(src))
            {
                var resolved = ResolveUrl(src, baseUrl);
                if (seen.Add(resolved))
                    urls.Add((resolved, null));
            }
        }

        foreach (Match m in VideoSrcRegex().Matches(html))
        {
            var src = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            if (!string.IsNullOrEmpty(src))
            {
                var resolved = ResolveUrl(src, baseUrl);
                if (seen.Add(resolved))
                    urls.Add((resolved, null));
            }
        }

        foreach (Match m in AnchorVideoRegex().Matches(html))
        {
            var href = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[4].Value;
            var labelRaw = m.Groups[1].Success ? m.Groups[3].Value : m.Groups[6].Value;
            var label = HttpUtility.HtmlDecode(labelRaw.Trim());
            if (!string.IsNullOrEmpty(href))
            {
                var resolved = ResolveUrl(href, baseUrl);
                if (seen.Add(resolved))
                    urls.Add((resolved, string.IsNullOrEmpty(label) ? null : label));
            }
        }

        foreach (Match m in OgVideoRegex().Matches(html))
        {
            var src = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            if (!string.IsNullOrEmpty(src) && seen.Add(src))
                urls.Add((src, null));
        }

        return urls;
    }

    private static string? ExtractTitle(string html)
    {
        var match = TitleRegex().Match(html);
        if (match.Success)
            return HttpUtility.HtmlDecode(match.Groups[1].Value.Trim());
        match = OgTitleRegex().Match(html);
        if (match.Success)
            return HttpUtility.HtmlDecode(match.Groups[1].Value.Trim());
        return null;
    }

    private static string ResolveUrl(string src, string baseUrl)
    {
        if (src.StartsWith("http://") || src.StartsWith("https://"))
            return src;
        try
        {
            var baseUri = new Uri(baseUrl);
            return new Uri(baseUri, src).AbsoluteUri;
        }
        catch
        {
            return src;
        }
    }

    private static string GetContainer(string url)
    {
        var ext = Path.GetExtension(new Uri(url).AbsolutePath);
        return ext.TrimStart('.').ToLowerInvariant();
    }

    private static bool IsAudio(string url)
    {
        var ext = Path.GetExtension(new Uri(url).AbsolutePath);
        return ext is ".mp3" or ".aac" or ".m4a" or ".wav" or ".flac" or ".ogg";
    }

    [GeneratedRegex(@"<source[^>]*?src\s*=\s*""([^""]+)""|<source[^>]*?src\s*=\s*'([^']+)'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VideoSourceRegex();

    [GeneratedRegex(@"<video[^>]*?src\s*=\s*""([^""]+)""|<video[^>]*?src\s*=\s*'([^']+)'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VideoSrcRegex();

    [GeneratedRegex(@"<a\s+[^>]*href\s*=\s*""([^""]+\.(mp4|mkv|webm|avi|mov|flv|wmv|mp3|aac|m4a))""[^>]*>([^<]*)</a>|<a\s+[^>]*href\s*=\s*'([^']+\.(mp4|mkv|webm|avi|mov|flv|wmv|mp3|aac|m4a))'[^>]*>([^<]*)</a>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnchorVideoRegex();

    [GeneratedRegex(@"<meta\s+[^>]*property\s*=\s*""og:video""[^>]*content\s*=\s*""([^""]+)""|<meta\s+[^>]*property\s*=\s*'og:video'[^>]*content\s*=\s*'([^']+)'",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OgVideoRegex();

    [GeneratedRegex(@"<title[^>]*>([^<]+)</title>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<meta\s+[^>]*property\s*=\s*""og:title""[^>]*content\s*=\s*""([^""]+)""|<meta\s+[^>]*property\s*=\s*'og:title'[^>]*content\s*=\s*'([^']+)'",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OgTitleRegex();
}
