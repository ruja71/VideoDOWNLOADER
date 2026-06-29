using System.Text.Json;

namespace VideoDownloader.Infrastructure.Models;

public static class GpuConfigurationLoader
{
    private const string FileName = "appsettings.json";

    public static GpuConfiguration Load(string? basePath = null)
    {
        basePath ??= AppDomain.CurrentDomain.BaseDirectory;
        var path = Path.Combine(basePath, FileName);

        if (!File.Exists(path))
            return new GpuConfiguration { Enabled = false };

        try
        {
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("hardwareAcceleration", out var hw))
                return new GpuConfiguration { Enabled = false };

            return JsonSerializer.Deserialize<GpuConfiguration>(hw.GetRawText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new GpuConfiguration { Enabled = false };
        }
        catch
        {
            return new GpuConfiguration { Enabled = false };
        }
    }
}
