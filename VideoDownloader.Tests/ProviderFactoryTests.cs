using VideoDownloader.Application.Services;
using VideoDownloader.Core.Exceptions;
using VideoDownloader.Core.Interfaces;
using VideoDownloader.Tests.Helpers;

namespace VideoDownloader.Tests;

public class ProviderFactoryTests
{
    [Fact]
    public void GetProvider_WithMatchingProvider_ReturnsProvider()
    {
        var provider = new MockVideoProvider("test");
        var factory = new ProviderFactory([provider]);

        var result = factory.GetProvider("test_url");

        Assert.Same(provider, result);
    }

    [Fact]
    public void GetProvider_WithNoMatch_ThrowsProviderNotFoundException()
    {
        var factory = new ProviderFactory([new MockVideoProvider("abc")]);

        Assert.Throws<ProviderNotFoundException>(() => factory.GetProvider("xyz"));
    }

    [Fact]
    public void GetProvider_WithMultipleProviders_ReturnsFirstMatch()
    {
        var first = new MockVideoProvider("common");
        var second = new MockVideoProvider("common");
        var factory = new ProviderFactory([first, second]);

        var result = factory.GetProvider("common_url");

        Assert.Same(first, result);
    }

    [Fact]
    public void GetAllProviders_ReturnsAllRegisteredProviders()
    {
        var first = new MockVideoProvider("a");
        var second = new MockVideoProvider("b");
        var factory = new ProviderFactory([first, second]);

        var all = factory.GetAllProviders();

        Assert.Equal(2, all.Count);
        Assert.Contains(first, all);
        Assert.Contains(second, all);
    }

    [Fact]
    public void GetAllProviders_WithEmptyList_ReturnsEmpty()
    {
        var factory = new ProviderFactory([]);

        var all = factory.GetAllProviders();

        Assert.Empty(all);
    }
}
