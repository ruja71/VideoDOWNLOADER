using VideoDownloader.UI.Localization;

namespace VideoDownloader.Tests;

public class LocalizationManagerTests
{
    public LocalizationManagerTests()
    {
        // Reset to known state before each test run
        LocalizationManager.Instance.CurrentCulture = "en";
    }

    [Fact]
    public void Instance_IsNotNull()
    {
        Assert.NotNull(LocalizationManager.Instance);
    }

    [Fact]
    public void Instance_IsSingleton()
    {
        var first = LocalizationManager.Instance;
        var second = LocalizationManager.Instance;
        Assert.Same(first, second);
    }

    [Fact]
    public void AvailableCultures_ContainsRequired()
    {
        var cultures = LocalizationManager.Instance.AvailableCultures;
        Assert.Contains("en", cultures);
        Assert.Contains("sr", cultures);
        Assert.Contains("hr", cultures);
        Assert.Contains("de", cultures);
        Assert.Contains("fr", cultures);
        Assert.Contains("es", cultures);
    }

    [Fact]
    public void Indexer_WithExistingKey_ReturnsValue()
    {
        var result = LocalizationManager.Instance["Header.Title"];
        Assert.Equal("Video Downloader", result);
    }

    [Fact]
    public void Indexer_WithMissingKey_ReturnsFallback()
    {
        var result = LocalizationManager.Instance["NonExistent.Key"];
        Assert.Equal("!NonExistent.Key!", result);
    }

    [Fact]
    public void SwitchToSerbian_ReturnsSerbianText()
    {
        LocalizationManager.Instance.CurrentCulture = "sr";
        var title = LocalizationManager.Instance["Header.Title"];
        Assert.Equal("Video Downloader", title);
    }

    [Fact]
    public void SwitchToCroatian_ReturnsCroatianText()
    {
        LocalizationManager.Instance.CurrentCulture = "hr";
        var title = LocalizationManager.Instance["Header.Title"];
        Assert.Equal("Video Downloader", title);
    }

    [Fact]
    public void SwitchToEnglish_ReturnsEnglishText()
    {
        LocalizationManager.Instance.CurrentCulture = "en";
        var title = LocalizationManager.Instance["Button.Download"];
        Assert.Equal("Download", title);
    }

    [Fact]
    public void SwitchCulture_RaisesPropertyChanged()
    {
        var raised = false;
        LocalizationManager.Instance.PropertyChanged += (_, _) => raised = true;
        LocalizationManager.Instance.CurrentCulture = "hr";
        Assert.True(raised);
    }

    [Fact]
    public void AvailableLanguageNames_ContainsRequired()
    {
        var names = LocalizationManager.Instance.AvailableLanguageNames;
        Assert.Contains("English", names);
        Assert.Contains("Srpski", names);
        Assert.Contains("Hrvatski", names);
        Assert.Contains("Deutsch", names);
        Assert.Contains("Français", names);
        Assert.Contains("Español", names);
    }

    [Fact]
    public void WindowTitle_IsNotEmpty()
    {
        var title = LocalizationManager.Instance["WindowTitle"];
        Assert.False(string.IsNullOrWhiteSpace(title));
    }
}
