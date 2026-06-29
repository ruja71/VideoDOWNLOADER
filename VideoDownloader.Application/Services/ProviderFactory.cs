using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Core.Entities;

namespace VideoDownloader.Application.Services;

/// <summary>Resolves the appropriate <see cref="IVideoProvider"/> for a given URL by iterating registered providers.</summary>
public class ProviderFactory
{
    private readonly IEnumerable<IVideoProvider> _providers;

    /// <param name="providers">All registered provider instances (injected via DI).</param>
    public ProviderFactory(IEnumerable<IVideoProvider> providers)
    {
        _providers = providers;
    }

    /// <summary>Returns the YtDlpProvider instance for downloading (best progress reporting).</summary>
    public IVideoProvider GetYtDlpProvider()
    {
        var ytDlp = _providers.FirstOrDefault(p => p.GetType().Name == "YtDlpProvider");
        return ytDlp ?? throw new InvalidOperationException("YtDlpProvider not registered.");
    }

    /// <summary>Returns the first provider that can handle the given URL.</summary>
    /// <exception cref="ProviderNotFoundException">If no matching provider is found.</exception>
    public IVideoProvider GetProvider(string url)
    {
        foreach (var provider in _providers)
        {
            if (provider.CanHandle(url))
                return provider;
        }

        throw new ProviderNotFoundException(url);
    }

    /// <summary>Returns all registered providers.</summary>
    public IReadOnlyList<IVideoProvider> GetAllProviders() =>
        _providers.ToArray();

    /// <summary>Tries each provider in order until one successfully returns metadata.</summary>
    /// <exception cref="ProviderNotFoundException">If no provider succeeds.</exception>
    public async Task<(IVideoProvider Provider, VideoMetadata Metadata)> GetProviderWithMetadataAsync(string url, CancellationToken ct)
    {
        List<Exception> exceptions = new();

        foreach (var provider in _providers)
        {
            if (!provider.CanHandle(url))
                continue;

            try
            {
                var metadata = await provider.GetMetadataAsync(url, ct);
                return (provider, metadata);
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        }

        throw new ProviderNotFoundException(url);
    }
}
