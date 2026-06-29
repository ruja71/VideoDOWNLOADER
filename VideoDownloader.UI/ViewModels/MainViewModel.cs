using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VideoDownloader.Application.Services;
using VideoDownloader.Core.Entities;
using VideoDownloader.Infrastructure.MediaEngine;
using VideoDownloader.Core.Models;
using VideoDownloader.UI.Localization;
using VideoDownloader.UI.Models;
using VideoDownloader.UI.Properties;
using VideoDownloader.UI.Services;

namespace VideoDownloader.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly DownloadManager _downloadManager;
    private readonly ProviderFactory _providerFactory;
    private readonly QueuePersistenceService _persistence;
    private readonly FFmpegWrapper _ffmpeg;
    private CancellationTokenSource? _converterCts;
    private readonly ClipboardWatcher _clipboardWatcher;
    private readonly BrowserIntegrationService _browserService;
    private readonly Action<DownloadTask> _onTaskAdded;

    [ObservableProperty]
    private string _url = string.Empty;

    [ObservableProperty]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private DownloadTask? _selectedTask;

    [ObservableProperty]
    private VideoMetadata? _currentMetadata;

    [ObservableProperty]
    private MediaStream? _selectedStream;

    [ObservableProperty]
    private bool _isStreamSelectorVisible;

    [ObservableProperty]
    private int _selectedLanguageIndex;

    [ObservableProperty]
    private bool _isDarkTheme = true;

    [ObservableProperty]
    private AppPage _currentPage = AppPage.Home;

    [ObservableProperty]
    private NavigationItem? _selectedNavItem;

    [ObservableProperty]
    private bool _isAdvancedFeaturesExpanded;

    [ObservableProperty]
    private bool _isClipboardMonitoringEnabled = true;

    [ObservableProperty]
    private int _downloadSpeedLimit;

    [ObservableProperty]
    private string _batchUrlInput = string.Empty;

    public ObservableCollection<MediaStream> AvailableStreams { get; } = new();
    public ObservableCollection<DownloadTask> Tasks { get; } = new();
    public ObservableCollection<NavigationItem> SidebarItems { get; }
    public ObservableCollection<string> BatchUrls { get; } = new();

    public string[] FormatOptions { get; } = { "Original", "MP4", "MKV", "MP3", "AAC" };

    [ObservableProperty]
    private string _selectedFormat = "Original";

    [ObservableProperty]
    private bool _isAudioOnly;

    partial void OnIsAudioOnlyChanged(bool value)
    {
        if (value && SelectedFormat is "Original")
            SelectedFormat = "MP3";
        else if (!value && SelectedFormat is "MP3")
            SelectedFormat = "Original";
        if (CurrentMetadata is not null)
            RefreshAvailableStreams();
    }

    [ObservableProperty]
    private bool _isSubtitleDownloadEnabled;

    public int RunningCount => _downloadManager.RunningCount;
    public int PendingCount => _downloadManager.PendingCount;
    public int CompletedCount => Tasks.Count(t => t.Status is DownloadStatus.Completed);
    public string TaskCount => Tasks.Count.ToString();

    public int MaxConcurrency
    {
        get => _downloadManager.MaxConcurrentDownloads;
        set
        {
            if (_downloadManager.MaxConcurrentDownloads != value)
            {
                _downloadManager.MaxConcurrentDownloads = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsMetadataLoaded => CurrentMetadata is not null;
    public string ThemeIcon => IsDarkTheme ? "☀️" : "🌙";
    public string ThemeLabel => IsDarkTheme ? "Light Mode" : "Dark Mode";
    public string AdvancedFeaturesToggle => IsAdvancedFeaturesExpanded ? "▼" : "▶";
    public string ClipboardToggleLabel => IsClipboardMonitoringEnabled ? "ON" : "OFF";
    public string[] AvailableLanguageNames => LocalizationManager.Instance.AvailableLanguageNames;
    public string[] AvailableCultures => LocalizationManager.Instance.AvailableCultures;
    public string DownloadSpeedLabel => DownloadSpeedLimit switch
    {
        0 => "Unlimited",
        < 1000 => $"{DownloadSpeedLimit} KB/s",
        _ => $"{DownloadSpeedLimit / 1000.0:F1} MB/s"
    };

    public string PageTitle => CurrentPage switch
    {
        AppPage.Home => "Home",
        AppPage.Downloads => "Downloads",
        AppPage.History => "History",
        AppPage.BatchTasks => "Batch Tasks",
        AppPage.Converter => "Converter",
        AppPage.Settings => "Settings",
        AppPage.About => "About",
        _ => "Home"
    };

    public string PageSubtitle => CurrentPage switch
    {
        AppPage.Home => "Download videos and audio",
        AppPage.Downloads => "Manage your downloads",
        AppPage.History => "Recently downloaded",
        AppPage.BatchTasks => "Download multiple URLs",
        AppPage.Converter => "Convert media formats",
        AppPage.Settings => "Configure the application",
        AppPage.About => "About VideoDOWNLOADER",
        _ => ""
    };

    public MainViewModel(DownloadManager downloadManager, ProviderFactory providerFactory, QueuePersistenceService persistence, FFmpegWrapper ffmpeg)
    {
        _downloadManager = downloadManager;
        _providerFactory = providerFactory;
        _persistence = persistence;
        _ffmpeg = ffmpeg;
        _outputDirectory = GetDefaultOutputDir();
        _isDarkTheme = true;
        _currentPage = AppPage.Home;
        _isClipboardMonitoringEnabled = true;

        SidebarItems = new ObservableCollection<NavigationItem>
        {
            new() { Icon = "🏠", Label = "Home", Page = AppPage.Home },
            new() { Icon = "⬇", Label = "Downloads", Page = AppPage.Downloads },
            new() { Icon = "📋", Label = "History", Page = AppPage.History },
            new() { Icon = "📦", Label = "Batch Tasks", Page = AppPage.BatchTasks },
            new() { Icon = "🔄", Label = "Converter", Page = AppPage.Converter },
            new() { Icon = "⚙", Label = "Settings", Page = AppPage.Settings },
            new() { Icon = "ℹ", Label = "About", Page = AppPage.About }
        };
        SelectedNavItem = SidebarItems[0];

        _onTaskAdded = _ => NotifyStatsChanged();
        _downloadManager.TaskProgress += OnTaskProgress;
        _downloadManager.TaskCompleted += OnTaskCompleted;
        _downloadManager.TaskAdded += _onTaskAdded;
        _downloadManager.TaskCompleted += OnDownloadCompleted;
        _downloadManager.PostDownloadAction = ConvertFileAsync;

        foreach (var t in _downloadManager.Queue)
            Tasks.Add(t);

        _clipboardWatcher = new ClipboardWatcher(OnClipboardUrl);
        _clipboardWatcher.IsEnabled = true;

        _browserService = new BrowserIntegrationService(DownloadFromUrl);
        _browserService.Start();

        LocalizationManager.Instance.PropertyChanged += OnLocalizationChanged;

        var savedLang = Settings.Language;
        if (string.IsNullOrEmpty(savedLang))
        {
            savedLang = "sr";
            Settings.Language = savedLang;
        }
        var idx = Array.IndexOf(LocalizationManager.Instance.AvailableCultures, savedLang);
        if (idx >= 0)
        {
            SelectedLanguageIndex = idx;
            LocalizationManager.Instance.CurrentCulture = savedLang;
        }
    }

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        var cultures = LocalizationManager.Instance.AvailableCultures;
        if (value >= 0 && value < cultures.Length)
        {
            LocalizationManager.Instance.CurrentCulture = cultures[value];
            Settings.Language = cultures[value];
            Settings.Save();
            NotifyStatsChanged();
            OnPropertyChanged(nameof(ThemeIcon));
            OnPropertyChanged(nameof(ThemeLabel));
        }
    }

    partial void OnCurrentPageChanged(AppPage value)
    {
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PageSubtitle));
        if (SidebarItems.FirstOrDefault(i => i.Page == value) is { } item)
            SelectedNavItem = item;
        if (value is AppPage.Converter or AppPage.History)
            RefreshCompletedDownloads();
    }

    partial void OnSelectedNavItemChanged(NavigationItem? value)
    {
        if (value is not null)
            CurrentPage = value.Page;
    }

    partial void OnUrlChanged(string value) => DownloadCommand.NotifyCanExecuteChanged();

    partial void OnCurrentMetadataChanged(VideoMetadata? value)
    {
        OnPropertyChanged(nameof(IsMetadataLoaded));
    }

    partial void OnIsAdvancedFeaturesExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(AdvancedFeaturesToggle));
    }

    partial void OnIsClipboardMonitoringEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(ClipboardToggleLabel));
        _clipboardWatcher.IsEnabled = value;
    }

    partial void OnDownloadSpeedLimitChanged(int value)
    {
        OnPropertyChanged(nameof(DownloadSpeedLabel));
        _downloadManager.DownloadSpeedLimitBytesPerSecond = value * 1024L;
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        OnPropertyChanged(nameof(ThemeIcon));
        OnPropertyChanged(nameof(ThemeLabel));
        ApplyTheme();
    }

    public Task DownloadFromUrl(string url, bool audioOnly = false)
    {
        var effectiveFormat = audioOnly ? "MP3" : SelectedFormat;
        return DownloadInternal(url.Trim(), audioOnly, effectiveFormat);
    }

    private async Task DownloadInternal(string url, bool audioOnly, string outputFormat)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        var (_, metadata) = await _providerFactory.GetProviderWithMetadataAsync(url, default);
        CurrentMetadata = metadata;

        AvailableStreams.Clear();
        foreach (var s in CurrentMetadata.Streams)
        {
            if (audioOnly && !s.IsAudioOnly) continue;
            AvailableStreams.Add(s);
        }

        var target = AvailableStreams.FirstOrDefault();
        if (target is not null)
            await StartDownloadWithStream(url, target, audioOnly, outputFormat);
        else
            await StartDownloadWithStream(url, null, audioOnly, outputFormat);
    }

    private void OnClipboardUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(Url))
            Url = url;
    }

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task Download()
    {
        var url = Url.Trim();
        if (string.IsNullOrWhiteSpace(url)) return;

        var (_, metadata) = await _providerFactory.GetProviderWithMetadataAsync(url, default);
        CurrentMetadata = metadata;
        RefreshAvailableStreams();

        if (AvailableStreams.Count > 1 && !IsAudioOnly)
        {
            SelectedStream = AvailableStreams.FirstOrDefault(s => !s.IsAudioOnly);
            IsStreamSelectorVisible = true;
            return;
        }

        var effectiveFormat = IsAudioOnly && SelectedFormat is "Original" ? "MP3" : SelectedFormat;
        var target = AvailableStreams.FirstOrDefault();
        await StartDownloadWithStream(url, target, IsAudioOnly, effectiveFormat);
    }

    private bool CanDownload() => !string.IsNullOrWhiteSpace(Url);

    private void RefreshAvailableStreams()
    {
        if (CurrentMetadata is null) return;
        AvailableStreams.Clear();
        foreach (var s in CurrentMetadata.Streams)
        {
            if (IsAudioOnly && !s.IsAudioOnly) continue;
            AvailableStreams.Add(s);
        }
    }

    [RelayCommand]
    private async Task ConfirmStream()
    {
        IsStreamSelectorVisible = false;
        if (CurrentMetadata is null) return;
        await StartDownloadWithStream(CurrentMetadata.Url, SelectedStream, false, SelectedFormat);
    }

    [RelayCommand]
    private void CancelStreamSelection() => IsStreamSelectorVisible = false;

    private async Task StartDownloadWithStream(string url, MediaStream? stream, bool audioOnly, string outputFormat)
    {
        DownloadTask task;
        if (stream is not null && !string.IsNullOrEmpty(stream.Url))
        {
            task = _downloadManager.EnqueueWithStream(url, OutputDirectory, stream.Url, stream.Label);
        }
        else
        {
            task = _downloadManager.Enqueue(url, OutputDirectory);
        }

        if (audioOnly && outputFormat is "Original")
            task.ConvertToFormat = "MP3";
        else
            task.ConvertToFormat = outputFormat != "Original" ? outputFormat : null;

        if (Tasks.All(t => t.Id != task.Id))
        {
            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == false)
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => Tasks.Add(task));
            else
                Tasks.Add(task);
        }
        task.ProgressPercent = 50;
        task.CurrentOperation = "Test progress...";
        Url = string.Empty;
        NotifyStatsChanged();
        IsStreamSelectorVisible = false;

        _downloadManager.ProgressReporter = new Progress<DownloadProgress>(p =>
        {
            task.ProgressPercent = p.Percent;
            task.CurrentOperation = p.CurrentOperation;
            try { System.IO.File.AppendAllText(@"C:\temp\vd-callback.log", $"pct={p.Percent:F1} op={p.CurrentOperation}{Environment.NewLine}"); } catch { }
        });
        await _downloadManager.ProcessAsync(task, null);
    }

    [RelayCommand]
    private void CancelTask(DownloadTask? task)
    {
        if (task is null) return;
        _downloadManager.CancelTask(task.Id);
        Tasks.Remove(task);
        _downloadManager.RemoveTask(task.Id);
        NotifyStatsChanged();
    }

    [RelayCommand]
    private void PauseTask(DownloadTask? task)
    {
        if (task is not null)
            _downloadManager.PauseTask(task.Id);
    }

    [RelayCommand]
    private void ResumeTask(DownloadTask? task)
    {
        if (task is not null)
            _downloadManager.ResumeTask(task.Id);
    }

    [RelayCommand]
    private void RemoveTask(DownloadTask? task)
    {
        if (task is null) return;
        _downloadManager.RemoveTask(task.Id);
        Tasks.Remove(task);
        CompletedDownloads.Remove(task);
        History.Remove(task);
        NotifyStatsChanged();
    }

    [RelayCommand]
    private void CopyTaskUrl(DownloadTask? task)
    {
        if (task is not null && !string.IsNullOrEmpty(task.Url))
        {
            System.Windows.Clipboard.SetText(task.Url);
        }
    }

    [RelayCommand]
    private void OpenTaskOutputFolder(DownloadTask? task)
    {
        if (task is not null && !string.IsNullOrEmpty(task.OutputPath))
        {
            var dir = System.IO.Path.GetDirectoryName(task.OutputPath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                System.Diagnostics.Process.Start("explorer.exe", dir);
        }
    }

    [RelayCommand]
    private async Task RetryTask(DownloadTask? task)
    {
        if (task is null) return;
        var url = task.Url;
        var audioOnly = task.ConvertToFormat is "mp3" or "aac" or "wav";
        await DownloadFromUrl(url, audioOnly);
    }

    [RelayCommand]
    private void ClearCompleted()
    {
        var completed = Tasks.Where(t => t.Status is DownloadStatus.Completed
            or DownloadStatus.Failed or DownloadStatus.Cancelled).ToList();

        foreach (var t in completed)
        {
            if (_downloadManager.RemoveTask(t.Id))
                Tasks.Remove(t);
        }
        NotifyStatsChanged();
    }

    [RelayCommand]
    private void RemoveAllTasks()
    {
        var all = Tasks.ToList();
        foreach (var t in all)
        {
            if (_downloadManager.RemoveTask(t.Id))
                Tasks.Remove(t);
        }
        NotifyStatsChanged();
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog();
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            OutputDirectory = dialog.SelectedPath;
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (!string.IsNullOrEmpty(OutputDirectory) && Directory.Exists(OutputDirectory))
            System.Diagnostics.Process.Start("explorer.exe", OutputDirectory);
    }

    [RelayCommand]
    private void ToggleTheme() => IsDarkTheme = !IsDarkTheme;

    private void ApplyTheme()
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var targetUri = IsDarkTheme
            ? "pack://application:,,,/VideoDownloader.UI;component/Themes/DarkTheme.xaml"
            : "pack://application:,,,/VideoDownloader.UI;component/Themes/LightTheme.xaml";
        var removeUri = IsDarkTheme
            ? "pack://application:,,,/VideoDownloader.UI;component/Themes/LightTheme.xaml"
            : "pack://application:,,,/VideoDownloader.UI;component/Themes/DarkTheme.xaml";

        try
        {
            var existing = app.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source?.ToString() == targetUri);
            if (existing is null)
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(targetUri) });
                existing = app.Resources.MergedDictionaries
                    .FirstOrDefault(d => d.Source?.ToString() == removeUri);
                if (existing is not null)
                    app.Resources.MergedDictionaries.Remove(existing);
            }
        }
        catch
        {
        }
    }

    [RelayCommand]
    private void NavigateToBatch() => CurrentPage = AppPage.BatchTasks;

    [RelayCommand]
    private void AddBatchUrl()
    {
        var url = BatchUrlInput?.Trim();
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!BatchUrls.Contains(url))
            BatchUrls.Add(url);
        BatchUrlInput = string.Empty;
    }

    [RelayCommand]
    private void RemoveBatchUrl(string? url)
    {
        if (url is not null)
            BatchUrls.Remove(url);
    }

    [RelayCommand]
    private async Task DownloadAllBatch()
    {
        var urls = BatchUrls.ToList();
        BatchUrls.Clear();
        foreach (var url in urls)
            await DownloadFromUrl(url);
    }

    [RelayCommand]
    private void ToggleAdvancedFeatures() => IsAdvancedFeaturesExpanded = !IsAdvancedFeaturesExpanded;

    private async Task ConvertFileAsync(DownloadTask task)
    {
        var format = task.ConvertToFormat?.ToLowerInvariant();
        if (string.IsNullOrEmpty(format) || format == "original")
            return;

        var inputPath = task.OutputPath;
        var dir = Path.GetDirectoryName(inputPath) ?? ".";
        var nameWithoutExt = Path.GetFileNameWithoutExtension(inputPath);

        var ext = format switch
        {
            "mp4" => ".mp4",
            "mkv" => ".mkv",
            "mp3" => ".mp3",
            "aac" => ".aac",
            _ => null
        };

        if (ext is null || string.Equals(Path.GetExtension(inputPath), ext, StringComparison.OrdinalIgnoreCase))
            return;

        var outputPath = Path.Combine(dir, $"{nameWithoutExt}{ext}");

        try
        {
            if (format is "mp4")
            {
                await _ffmpeg.ConvertToMp4Async(inputPath, outputPath);
            }
            else
            {
                var ffmpegArgs = format switch
                {
                    "mkv" => new[] { "-i", inputPath, "-c", "copy", "-y", outputPath },
                    "mp3" => new[] { "-i", inputPath, "-vn", "-c:a", "libmp3lame", "-q:a", "2", "-y", outputPath },
                    "aac" => new[] { "-i", inputPath, "-vn", "-c:a", "aac", "-b:a", "192k", "-y", outputPath },
                    _ => null
                };

                if (ffmpegArgs is null) return;

                var psi = new System.Diagnostics.ProcessStartInfo(_ffmpeg.FindFfmpegPath())
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true
                };
                foreach (var arg in ffmpegArgs)
                    psi.ArgumentList.Add(arg);
                using var process = new System.Diagnostics.Process { StartInfo = psi };
                process.Start();
                var stderr = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0)
                {
                    task.ErrorMessage = $"Conversion failed (exit code {process.ExitCode}): {stderr}";
                    return;
                }
            }

            task.OutputPath = outputPath;

            if (File.Exists(outputPath) && !string.Equals(inputPath, outputPath, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(inputPath); } catch { }
            }
        }
        catch (Exception ex)
        {
            task.ErrorMessage = $"Conversion failed: {ex.Message}";
        }
    }

    private void OnTaskProgress(DownloadTask task)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() =>
            {
                NotifyStatsChanged();
            });
        }
        else
        {
            NotifyStatsChanged();
        }
    }

    private void OnTaskCompleted(DownloadTask task)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        app.Dispatcher.Invoke(() =>
        {
            AddToHistory(task);
            NotifyStatsChanged();
            RefreshCompletedDownloads();
        });
    }

    private void OnDownloadCompleted(DownloadTask task)
    {
        if (task.Status == DownloadStatus.Completed && !string.IsNullOrEmpty(task.Title))
        {
            NotificationService.ShowDownloadComplete(task.Title);
        }
    }

    public void LoadPersistedQueue()
    {
        var saved = _persistence.Load();
        foreach (var task in saved)
        {
            if (task.Status is DownloadStatus.Running)
                task.Status = DownloadStatus.Paused;

            _downloadManager.AddExistingTask(task);
            Tasks.Add(task);
        }
    }

    public void SaveQueue() => _persistence.Save(Tasks.ToList());

    // Converter page

    public string[] ConverterFormats { get; } = { "MP4", "MKV", "AVI", "MOV", "WEBM", "GIF", "MP3", "AAC", "WAV", "FLAC", "OGG" };
    public string[] ConverterResolutions { get; } = { "Original", "1920x1080 (1080p)", "1280x720 (720p)", "854x480 (480p)", "640x360 (360p)" };
    public string[] ConverterVideoCodecs { get; } = { "H.264", "H.265/HEVC" };
    public string[] ConverterAudioCodecs { get; } = { "AAC", "MP3", "FLAC", "Copy (no re-encode)" };
    public string[] ConverterSubtitleOptions { get; } = { "None", "Burn subtitles" };

    [ObservableProperty]
    private string _converterInputPath = string.Empty;

    [ObservableProperty]
    private string _converterOutputFormat = "MP4";

    [ObservableProperty]
    private string _converterOutputPath = string.Empty;

    [ObservableProperty]
    private string _converterProgressMessage = string.Empty;

    [ObservableProperty]
    private bool _isConverterBusy;

    [ObservableProperty]
    private double _converterProgressValue;

    [ObservableProperty]
    private bool _converterProgressIndeterminate;

    [ObservableProperty]
    private string _converterSelectedResolution = "Original";

    [ObservableProperty]
    private string _converterSelectedVideoCodec = "H.264";

    [ObservableProperty]
    private string _converterSelectedAudioCodec = "AAC";

    [ObservableProperty]
    private string _converterSelectedSubtitle = "None";

    [ObservableProperty]
    private string _converterSubtitlePath = string.Empty;

    public string ConverterSubtitleFileName =>
        string.IsNullOrEmpty(ConverterSubtitlePath) ? "" : Path.GetFileName(ConverterSubtitlePath);

    public string ConverterInputFileName =>
        string.IsNullOrEmpty(ConverterInputPath) ? "" : Path.GetFileName(ConverterInputPath);

    public string ConverterInputFormat =>
        string.IsNullOrEmpty(ConverterInputPath) ? "" : (Path.GetExtension(ConverterInputPath)?.TrimStart('.').ToUpperInvariant() ?? "");

    public string ConverterInputFileSize
    {
        get
        {
            if (string.IsNullOrEmpty(ConverterInputPath) || !File.Exists(ConverterInputPath))
                return "";
            try
            {
                var size = new FileInfo(ConverterInputPath).Length;
                return size switch
                {
                    < 1024 => $"{size} B",
                    < 1024 * 1024 => $"{size / 1024.0:F1} KB",
                    < 1024 * 1024 * 1024 => $"{size / (1024.0 * 1024):F1} MB",
                    _ => $"{size / (1024.0 * 1024 * 1024):F2} GB"
                };
            }
            catch { return ""; }
        }
    }

    public string ConverterOutputFileName
    {
        get
        {
            if (!string.IsNullOrEmpty(ConverterOutputPath))
                return Path.GetFileName(ConverterOutputPath);
            if (string.IsNullOrEmpty(ConverterInputPath) || string.IsNullOrEmpty(ConverterOutputFormat))
                return "";
            var name = Path.GetFileNameWithoutExtension(ConverterInputPath);
            var ext = ConverterOutputFormat.ToLowerInvariant();
            return $"{name}.{ext}";
        }
    }

    private void UpdateConverterOutputPath()
    {
        if (string.IsNullOrEmpty(ConverterInputPath))
            return;
        var dir = Path.GetDirectoryName(ConverterInputPath) ?? ".";
        var name = Path.GetFileNameWithoutExtension(ConverterInputPath);
        var ext = ConverterOutputFormat.ToLowerInvariant();
        ConverterOutputPath = Path.Combine(dir, $"{name}_converted.{ext}");
    }

    partial void OnConverterInputPathChanged(string value)
    {
        OnPropertyChanged(nameof(ConverterInputFileName));
        OnPropertyChanged(nameof(ConverterInputFormat));
        OnPropertyChanged(nameof(ConverterInputFileSize));
        OnPropertyChanged(nameof(ConverterOutputFileName));
        ConverterProgressMessage = string.Empty;
        if (!string.IsNullOrEmpty(value))
            UpdateConverterOutputPath();
    }

    partial void OnConverterOutputFormatChanged(string value)
    {
        OnPropertyChanged(nameof(ConverterOutputFileName));
        ConverterProgressMessage = string.Empty;
        if (!string.IsNullOrEmpty(ConverterInputPath))
            UpdateConverterOutputPath();
    }

    partial void OnConverterOutputPathChanged(string value)
    {
        OnPropertyChanged(nameof(ConverterOutputFileName));
    }

    partial void OnConverterSubtitlePathChanged(string value)
    {
        OnPropertyChanged(nameof(ConverterSubtitleFileName));
    }

    public ObservableCollection<DownloadTask> CompletedDownloads { get; } = new();
    public ObservableCollection<DownloadTask> History { get; } = new();

    private void RefreshCompletedDownloads()
    {
        CompletedDownloads.Clear();
        foreach (var t in Tasks.Where(t => t.Status is DownloadStatus.Completed && !string.IsNullOrEmpty(t.OutputPath) && File.Exists(t.OutputPath)))
            CompletedDownloads.Add(t);
    }

    private void AddToHistory(DownloadTask task)
    {
        if (History.All(t => t.Id != task.Id))
        {
            History.Add(task);
            try { System.IO.File.AppendAllText(@"C:\temp\vd-history.log", $"Added to history: {task.Id} {task.Title} {task.Status} {Environment.NewLine}"); } catch { }
        }
    }

    [RelayCommand]
    private void BrowseConverterInput()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select media file to convert",
            Filter = "Media files|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.gif;*.mp3;*.aac;*.wav;*.flac;*.ogg|All files|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            ConverterInputPath = dlg.FileName;
        }
    }

    [RelayCommand]
    private void BrowseConverterSubtitle()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select subtitle file",
            Filter = "Subtitle files|*.srt;*.ass;*.ssa;*.vtt|All files|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            ConverterSubtitlePath = dlg.FileName;
        }
    }

    [RelayCommand]
    private void BrowseConverterOutput()
    {
        if (string.IsNullOrEmpty(ConverterOutputFormat)) return;
        var ext = ConverterOutputFormat.ToLowerInvariant();
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save converted file as",
            Filter = $"{ConverterOutputFormat} files|*.{ext}|All files|*.*",
            FileName = ConverterOutputFileName
        };
        if (dlg.ShowDialog() == true)
        {
            ConverterOutputPath = dlg.FileName;
        }
    }

    [RelayCommand]
    private void SelectCompletedFile(DownloadTask task)
    {
        if (task?.OutputPath is not null)
            ConverterInputPath = task.OutputPath;
    }

    [RelayCommand]
    private async Task RunConverter()
    {
        if (string.IsNullOrEmpty(ConverterInputPath) || string.IsNullOrEmpty(ConverterOutputFormat))
            return;

        if (!File.Exists(ConverterInputPath))
        {
            ConverterProgressMessage = "Input file not found.";
            return;
        }

        var inputExt = Path.GetExtension(ConverterInputPath)?.TrimStart('.').ToLowerInvariant() ?? "";
        var outputExt = ConverterOutputFormat.ToLowerInvariant();

        if (inputExt == outputExt)
        {
            ConverterProgressMessage = "Input and output formats are the same.";
            return;
        }

        _converterCts?.Dispose();
        _converterCts = new CancellationTokenSource();
        IsConverterBusy = true;
        ConverterProgressValue = 0;
        ConverterProgressIndeterminate = true;
        ConverterProgressMessage = $"Converting to {ConverterOutputFormat}...";

        try
        {
            var outputPath = ConverterOutputPath;
            if (string.IsNullOrEmpty(outputPath))
            {
                var dir = Path.GetDirectoryName(ConverterInputPath) ?? ".";
                var nameWithoutExt = Path.GetFileNameWithoutExtension(ConverterInputPath);
                outputPath = Path.Combine(dir, $"{nameWithoutExt}.{outputExt}");
            }

            var ffmpegPath = _ffmpeg.FindFfmpegPath();
            var ffprobePath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ffmpegPath) ?? ".", "ffprobe.exe");
            double totalDurationSeconds = 0;
            try
            {
                var probePsi = new System.Diagnostics.ProcessStartInfo(ffprobePath)
                {
                    Arguments = $"-v error -show_entries format=duration -of csv=p=0 \"{ConverterInputPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var probe = new System.Diagnostics.Process { StartInfo = probePsi };
                probe.Start();
                var durStr = await probe.StandardOutput.ReadToEndAsync();
                await probe.WaitForExitAsync();
                if (probe.ExitCode == 0 && double.TryParse(durStr.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var dur))
                    totalDurationSeconds = dur;
            }
            catch { }

            var ffArgs = new System.Collections.Generic.List<string> { "-i", ConverterInputPath };

            bool isVideo = outputExt is "mp4" or "mkv" or "avi" or "mov" or "webm" or "gif";
            bool isAudio = outputExt is "mp3" or "aac" or "wav" or "flac" or "ogg";

            if (isVideo)
            {
                switch (outputExt)
                {
                    case "mp4":
                    case "mov":
                    case "mkv":
                        if (ConverterSelectedVideoCodec == "H.265/HEVC")
                        {
                            ffArgs.Add("-c:v"); ffArgs.Add("libx265"); ffArgs.Add("-preset"); ffArgs.Add("medium");
                        }
                        else
                        {
                            ffArgs.Add("-c:v"); ffArgs.Add("libx264"); ffArgs.Add("-preset"); ffArgs.Add("medium");
                        }
                        break;
                    case "avi":
                        ffArgs.Add("-c:v"); ffArgs.Add("mpeg4"); ffArgs.Add("-q:v"); ffArgs.Add("5");
                        break;
                    case "webm":
                        ffArgs.Add("-c:v"); ffArgs.Add("libvpx"); ffArgs.Add("-crf"); ffArgs.Add("10"); ffArgs.Add("-b:v"); ffArgs.Add("1M");
                        break;
                    case "gif":
                        ffArgs.Add("-c:v"); ffArgs.Add("gif");
                        break;
                }

                var vfList = new System.Collections.Generic.List<string>();
                if (outputExt == "gif")
                    vfList.Add("fps=10");
                string? scaleRes = ConverterSelectedResolution switch
                {
                    "1920x1080 (1080p)" => "scale=1920:1080:flags=lanczos",
                    "1280x720 (720p)" => "scale=1280:720:flags=lanczos",
                    "854x480 (480p)" => "scale=854:480:flags=lanczos",
                    "640x360 (360p)" => "scale=640:360:flags=lanczos",
                    _ => null
                };
                if (scaleRes is not null)
                    vfList.Add(scaleRes);

                bool burnSubtitles = ConverterSelectedSubtitle == "Burn subtitles";
                if (burnSubtitles)
                {
                    string subtitleSrc = !string.IsNullOrEmpty(ConverterSubtitlePath) && File.Exists(ConverterSubtitlePath)
                        ? ConverterSubtitlePath
                        : ConverterInputPath;
                    if (File.Exists(subtitleSrc))
                        vfList.Add($"subtitles={subtitleSrc.Replace("\\", "/").Replace(":", "\\\\:")}");
                }

                if (vfList.Count > 0)
                {
                    ffArgs.Add("-vf");
                    ffArgs.Add(string.Join(",", vfList));
                }

                switch (ConverterSelectedAudioCodec)
                {
                    case "MP3":
                        ffArgs.Add("-c:a"); ffArgs.Add("libmp3lame"); ffArgs.Add("-q:a"); ffArgs.Add("2");
                        break;
                    case "FLAC":
                        ffArgs.Add("-c:a"); ffArgs.Add("flac");
                        break;
                    case "Copy (no re-encode)":
                        ffArgs.Add("-c:a"); ffArgs.Add("copy");
                        break;
                    default:
                        ffArgs.Add("-c:a"); ffArgs.Add("aac");
                        break;
                }

                if (outputExt is "mp4" or "mkv")
                {
                    if (burnSubtitles)
                    { ffArgs.Add("-c:s"); ffArgs.Add("mov_text"); }
                    else
                    { ffArgs.Add("-sn"); }
                }
            }
            else if (isAudio)
            {
                ffArgs.Add("-vn");
                switch (ConverterSelectedAudioCodec)
                {
                    case "MP3":
                        ffArgs.Add("-c:a"); ffArgs.Add("libmp3lame"); ffArgs.Add("-q:a"); ffArgs.Add("2");
                        break;
                    case "FLAC":
                        ffArgs.Add("-c:a"); ffArgs.Add("flac");
                        break;
                    case "Copy (no re-encode)":
                        ffArgs.Add("-c:a"); ffArgs.Add("copy");
                        break;
                    default:
                        ffArgs.Add("-c:a"); ffArgs.Add("aac"); ffArgs.Add("-b:a"); ffArgs.Add("192k");
                        break;
                }
            }

            ffArgs.Add("-y");
            ffArgs.Add(outputPath);

            var progressFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"vd-conv-{System.Guid.NewGuid():N}.txt");
            ffArgs.InsertRange(0, new[] { "-progress", progressFile, "-nostats" });

            var psi = new System.Diagnostics.ProcessStartInfo(_ffmpeg.FindFfmpegPath())
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            foreach (var arg in ffArgs)
                psi.ArgumentList.Add(arg);
            using var process = new System.Diagnostics.Process { StartInfo = psi };
            using var cancelReg = _converterCts.Token.Register(() => { try { process.Kill(); } catch { } });
            process.Start();
            var stderrTask = process.StandardError.ReadToEndAsync();

            var pollTask = System.Threading.Tasks.Task.Run(async () =>
            {
                long lastUs = 0;
                while (true)
                {
                    try
                    {
                        if (System.IO.File.Exists(progressFile))
                        {
                            using var fs = new System.IO.FileStream(progressFile, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
                            using var sr = new System.IO.StreamReader(fs, System.Text.Encoding.UTF8);
                            var text = sr.ReadToEnd();
                            foreach (var l in text.Split('\n'))
                            {
                                if (l.StartsWith("out_time_us=") && long.TryParse(l.AsSpan(12), out var us))
                                    lastUs = us;
                            }
                            if (lastUs > 0 && totalDurationSeconds > 0)
                            {
                                var pct = System.Math.Min(99, (lastUs / 1_000_000.0) / totalDurationSeconds * 100);
                                _ = System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                                {
                                    ConverterProgressIndeterminate = false;
                                    ConverterProgressValue = pct;
                                    ConverterProgressMessage = $"Converting... {pct:F0}%";
                                });
                            }
                        }
                    }
                    catch { }
                    if (process.HasExited || _converterCts.IsCancellationRequested)
                        break;
                    await System.Threading.Tasks.Task.Delay(200);
                }
            });

            try
            {
                await Task.WhenAll(process.WaitForExitAsync(), pollTask, stderrTask);
            }
            finally
            {
                try { System.IO.File.Delete(progressFile); } catch { }
            }

            if (process.ExitCode == 0)
            {
                ConverterProgressIndeterminate = false;
                ConverterProgressMessage = $"Conversion complete: {ConverterOutputFileName}";
                ConverterProgressValue = 100;
            }
            else if (_converterCts.IsCancellationRequested)
            {
                ConverterProgressMessage = "Conversion cancelled.";
                ConverterProgressValue = 0;
            }
            else
            {
                ConverterProgressMessage = $"Conversion failed (exit code {process.ExitCode})";
                ConverterProgressValue = 0;
            }
        }
        catch (Exception ex)
        {
            ConverterProgressMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsConverterBusy = false;
            _converterCts?.Dispose();
            _converterCts = null;
        }
    }

    [RelayCommand]
    private void CancelConverter()
    {
        _converterCts?.Cancel();
    }

    public void Dispose()
    {
        _downloadManager.TaskProgress -= OnTaskProgress;
        _downloadManager.TaskCompleted -= OnTaskCompleted;
        _downloadManager.TaskAdded -= _onTaskAdded;
        _downloadManager.TaskCompleted -= OnDownloadCompleted;
        LocalizationManager.Instance.PropertyChanged -= OnLocalizationChanged;
        _clipboardWatcher.Dispose();
        _browserService.Dispose();
    }

    private void OnLocalizationChanged(object? _, PropertyChangedEventArgs __)
    {
        NotifyStatsChanged();
        OnPropertyChanged(nameof(ThemeIcon));
        OnPropertyChanged(nameof(ThemeLabel));
    }

    private void NotifyStatsChanged()
    {
        OnPropertyChanged(nameof(RunningCount));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(CompletedCount));
        OnPropertyChanged(nameof(TaskCount));
        OnPropertyChanged(nameof(MaxConcurrency));
    }

    private static string GetDefaultOutputDir()
    {
        var dir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string SelectedStreamLabel => SelectedStream?.Label ?? "";
}
