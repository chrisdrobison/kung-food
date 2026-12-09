using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>Fetches a public web page on behalf of an import. It never returns a page from a non-public address and never throws for a page it cannot get.</summary>
public interface IPageFetcher
{
    Task<PageFetchOutcome> FetchAsync(Uri url, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches the image a page names, under every guard a page fetch has and with limits of its own (15 MB, counted while reading).
    /// It never returns an image from a non-public address and never throws for one it cannot get.
    /// </summary>
    Task<ImageFetchOutcome> FetchImageAsync(Uri url, CancellationToken cancellationToken = default);
}
