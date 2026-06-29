using Microsoft.Extensions.DependencyInjection;
using VideoDownloader.Application.Services;

namespace VideoDownloader.Application;

/// <summary>Dependency injection registration for the Application layer.</summary>
public static class ServiceRegistration
{
    /// <summary>Registers Application-layer services (ProviderFactory, DownloadManager).</summary>
    public static IServiceCollection AddVideoDownloaderApplication(this IServiceCollection services)
    {
        services.AddSingleton<ProviderFactory>();
        services.AddSingleton<DownloadManager>();
        services.AddSingleton<QueuePersistenceService>();
        return services;
    }
}
