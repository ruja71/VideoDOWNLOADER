using System.ComponentModel;
using System.IO;
using System.Text.Json;

namespace VideoDownloader.UI.Localization;

public sealed class LocalizationManager : INotifyPropertyChanged
{
    public static LocalizationManager Instance { get; } = new();

    private Dictionary<string, string> _strings = new();
    private string _currentCulture = "sr";

    public string CurrentCulture
    {
        get => _currentCulture;
        set
        {
            if (_currentCulture != value)
            {
                _currentCulture = value;
                LoadCulture(value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            }
        }
    }

    public string this[string key]
    {
        get => _strings.TryGetValue(key, out var value) ? value : $"!{key}!";
    }

    public string[] AvailableCultures { get; } = { "en", "sr", "hr", "de", "fr", "es", "it", "ru", "pt", "nl", "pl", "tr", "ja", "zh", "ar", "sv", "da", "cs", "hu", "ro", "sk", "sl", "bg", "uk", "el", "he", "th", "vi", "id", "ko", "no", "fi", "lt", "lv", "et", "ms" };
    public string[] AvailableLanguageNames { get; } = { "English", "Srpski", "Hrvatski", "Deutsch", "Français", "Español", "Italiano", "Русский", "Português", "Nederlands", "Polski", "Türkçe", "日本語", "中文", "العربية", "Svenska", "Dansk", "Čeština", "Magyar", "Română", "Slovenčina", "Slovenščina", "Български", "Українська", "Ελληνικά", "עברית", "ไทย", "Tiếng Việt", "Bahasa Indonesia", "한국어", "Norsk", "Suomi", "Lietuvių", "Latviešu", "Eesti", "Bahasa Melayu" };

    private LocalizationManager()
    {
        LoadCulture("sr");
    }

private void LoadCulture(string culture)
{
    try
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var filePath = Path.Combine(baseDir, "Localization", $"strings.{culture}.json");

        if (File.Exists(filePath))
        {
            var json = File.ReadAllText(filePath);
            var doc = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            if (doc != null && doc.TryGetValue("strings", out var stringsElement))
            {
                _strings = JsonSerializer.Deserialize<Dictionary<string, string>>(stringsElement.GetRawText()) ?? new Dictionary<string, string>();
            }
        }
        else
        {
            _strings = new Dictionary<string, string>();
        }
    }
    catch
    {
        _strings = new Dictionary<string, string>();
    }
}

    public event PropertyChangedEventHandler? PropertyChanged;
}
