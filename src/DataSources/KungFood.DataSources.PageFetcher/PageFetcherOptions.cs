namespace KungFood.DataSources.PageFetcher;

/// <summary>The limits of a page fetch, bound from the <c>PageFetcher</c> section. The defaults are the safe ones.</summary>
public sealed class PageFetcherOptions
{
    public const string Section = "PageFetcher";

    /// <summary>The most body bytes read, counted after decompression while reading.</summary>
    public long MaxBytes { get; init; } = 5L * 1024 * 1024;

    /// <summary>The time the whole fetch may take, robots.txt, redirects and body included.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>The most body bytes read of an image, counted after decompression while reading. The same limit as a recipe's photo.</summary>
    public long ImageMaxBytes { get; init; } = KungFood.Domain.Imports.ImportImageRules.MaxBytes;

    /// <summary>The time a whole image fetch may take, robots.txt, redirects and body included.</summary>
    public TimeSpan ImageTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>The most redirects followed by hand.</summary>
    public int MaxRedirects { get; init; } = 5;

    /// <summary>Sent as the User-Agent. Its product token, before the slash, is the name robots.txt rules are matched against.</summary>
    public string UserAgent { get; init; } = "KungFoodImporter/1.0";

    /// <summary>
    /// For tests only: lets a loopback address be fetched, on any port, so a test can serve a page from a local server.
    /// Never set it for a running system; with it on, the fetcher can reach services on its own machine.
    /// </summary>
    public bool AllowLoopbackForTests { get; init; }
}
