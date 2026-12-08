using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>Fetches a public web page on behalf of an import. It never returns a page from a non-public address and never throws for a page it cannot get.</summary>
public interface IPageFetcher
{
    Task<PageFetchOutcome> FetchAsync(Uri url, CancellationToken cancellationToken = default);
}
