# Video Downloader

Universal video downloader with Clean Architecture and Provider Pattern. Supports YouTube, HLS streams, HTML page scraping, and direct media file links.

## Features

- **YouTube** — downloads via YoutubeExplode, automatically muxes video+audio with FFmpeg
- **HLS streams** — parallel chunk download for `.m3u8` playlists, concatenated via FFmpeg
- **Direct links** — HTTP download for `.mp4`, `.mkv`, `.webm`, `.avi`, `.mov`, `.mp3`, and more
- **HTML scraping** — extracts video URLs from any webpage (supports `<video>`, `<source>`, `<a>` links, `og:video` meta tags)
- **Audio-only mode** — toggle to download only audio streams (auto-selects MP3)
- **Format conversion** — post-download conversion to MP4, MKV, MP3, or AAC via FFmpeg
- **Concurrent downloads** — configurable 1–10 simultaneous downloads with slider control
- **Pause/Resume/Cancel** — per-task lifecycle control
- **Queue persistence** — download queue saved automatically and restored on restart
- **Localization** — runtime switching between English, Serbian, and Croatian
- **Dark/Light theme** — toggle theme in the header
- **Clipboard monitoring** — auto-detects copied URLs
- **Drag-and-drop** — drop URLs onto the window to start downloading
- **Keyboard shortcuts** — Ctrl+V to paste URL, Enter to start download
- **Browser integration** — local HTTP server (port 9876) + Chrome/Edge extension
- **Windows toast notification** — NotifyIcon balloon on download completion
- **Modern WPF UI** — MVVM architecture with CommunityToolkit.Mvvm, card-based design

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [FFmpeg](https://ffmpeg.org/download.html) — required for YouTube muxing and HLS chunk merging, audio conversion.
  The app can auto-download FFmpeg on first run if not found in PATH or app directory.

## Build & Run

```bash
git clone <repo-url>
cd VideoDownloader
dotnet build VideoDownloader.UI -c Release
dotnet publish VideoDownloader.UI -c Release -o ./publish
./publish/VideoDownloader.UI.exe
```

### Installer

A pre-built Inno Setup installer is available at `Installer/VideoDownloader-Setup-1.0.0.exe`.
It includes a custom page with license agreement, disclaimer, and privacy policy — user must accept before proceeding.

To rebuild the installer:
```
& "C:\Program Files\Inno Setup 6\ISCC.exe" Installer\setup.iss
```

## Run Tests

```bash
dotnet test VideoDownloader.Tests
```

(118 tests covering providers, download manager, queue persistence, localization, and factory)

## Architecture

```
VideoDownloader.sln
├── VideoDownloader.Core             (no dependencies)
│   ├── Interfaces/IVideoProvider.cs  — provider contract
│   ├── Entities/                     — VideoMetadata, MediaStream, DownloadTask
│   ├── Models/                       — DownloadProgress
│   └── Exceptions/                   — ProviderNotFoundException, DownloadFailedException
├── VideoDownloader.Infrastructure   (depends on Core)
│   ├── Providers/
│   │   ├── YouTube/                  — YoutubeExplode-based provider
│   │   ├── DirectLinkProvider/       — HTTP download for direct file URLs
│   │   ├── HLSProvider/              — .m3u8 playlist downloader
│   │   └── ScraperProvider/          — HTML page video extractor (regex-based)
│   ├── MediaEngine/FFmpegWrapper     — FFmpeg process wrapper (merge, concat, convert)
│   └── ServiceRegistration.cs        — DI registration
├── VideoDownloader.Application      (depends on Core)
│   ├── Services/
│   │   ├── ProviderFactory           — resolves IVideoProvider by URL
│   │   └── DownloadManager           — queue, dynamic concurrency, cancel/pause/resume
│   └── ServiceRegistration.cs        — DI registration
├── VideoDownloader.UI               (depends on Application, Infrastructure)
│   ├── ViewModels/MainViewModel      — MVVM ViewModel (all features wired)
│   ├── Localization/                 — JSON-based EN/SRB/HR LocalizationManager
│   ├── Services/                     — ClipboardWatcher, BrowserIntegrationService, NotificationService
│   ├── Themes/                       — LightTheme.xaml / DarkTheme.xaml
│   ├── Converters/                   — Status converters, visibility converters
│   └── MainWindow.xaml               — modern card-based UI with quality selector
├── VideoDownloader.Tests            (xUnit + Moq)
│   ├── ProviderFactoryTests
│   ├── DownloadManagerTests
│   ├── DirectLinkProviderTests
│   ├── HLSProviderTests
│   ├── FFmpegWrapperTests
│   ├── QueuePersistenceServiceTests
│   ├── YouTubeProviderTests
│   ├── ScraperProviderTests
│   └── LocalizationManagerTests
└── BrowserExtension/               (Chrome/Edge Manifest V3)
    ├── manifest.json
    ├── content.js
    ├── background.js
    ├── popup.html
    └── icons/
```

## Adding a New Provider

1. Create a class implementing `IVideoProvider` in `VideoDownloader.Infrastructure.Providers`
2. Implement `CanHandle`, `GetMetadataAsync`, and `DownloadAsync`
3. Register in `Infrastructure/ServiceRegistration.cs`
4. The `ProviderFactory` automatically discovers it via DI

## Browser Extension

The extension adds "Download Video" and "Download Audio" buttons on video pages.
It communicates with the app via `localhost:9876`. To install:

1. Build or run the app (starts the HTTP server automatically)
2. Open Chrome/Edge → `chrome://extensions`
3. Enable Developer mode → Load unpacked → select `BrowserExtension/`

## License

MIT
