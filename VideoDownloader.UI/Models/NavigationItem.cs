namespace VideoDownloader.UI.Models;

public class NavigationItem
{
    public string Icon { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public AppPage Page { get; init; }
}

public enum AppPage
{
    Home,
    Downloads,
    History,
    BatchTasks,
    Converter,
    Settings,
    About
}
