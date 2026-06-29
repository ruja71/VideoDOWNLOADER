using Microsoft.Extensions.DependencyInjection;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Infrastructure.MediaEngine;
using VideoDownloader.Infrastructure.Providers.DirectLinkProvider;
using VideoDownloader.Infrastructure.Providers.HLSProvider;
using VideoDownloader.Infrastructure.Providers.ScraperProvider;
using VideoDownloader.Infrastructure.Providers.YouTube;
using VideoDownloader.Infrastructure.Providers.YtDlpProvider;

namespace VideoDownloader.Infrastructure;

/// <summary>Dependency injection registration for the Infrastructure layer.</summary>
public static class ServiceRegistration
{
    /// <summary>Registers Infrastructure-layer services: FFmpegWrapper and all video providers.</summary>
    public static IServiceCollection AddVideoDownloaderInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<FFmpegWrapper>();
        services.AddSingleton<IVideoProvider, DirectLinkProvider>();
        services.AddSingleton<IVideoProvider, HLSProvider>();
        services.AddSingleton<IVideoProvider, YouTubeProvider>();
        services.AddSingleton<IVideoProvider, YtDlpProvider>();
        services.AddSingleton<IVideoProvider, ScraperProvider>();
        return services;
    }
}
