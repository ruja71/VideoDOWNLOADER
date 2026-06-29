using System.IO;
using System.Text.Json;

namespace VideoDownloader.UI.Properties;

public static class Settings
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VideoDownloader", "settings.json");

    public static string Language { get; set; } = "en";

    static Settings()
    {
        Load();
    }

    public static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var data = new Dictionary<string, string>
            {
                ["Language"] = Language
            };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data));
        }
        catch
        {
        }
    }

    private static void Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (data != null)
                {
                    if (data.TryGetValue("Language", out var lang))
                        Language = lang;
                }
            }
        }
        catch
        {
        }
    }
}
