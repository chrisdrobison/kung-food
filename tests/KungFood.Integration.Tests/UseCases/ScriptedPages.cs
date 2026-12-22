using System.Collections.Concurrent;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The page fetcher of the use-case system: no network. Every script is keyed by the address, and a test gets addresses nobody else has
/// (<see cref="CreateUrl"/>), so tests that share the system never see each other's pages, however late a cascaded message fetches them.
/// </summary>
public sealed class ScriptedPages : IPageFetcher
{
    private readonly ConcurrentDictionary<Uri, PageFetchOutcome> _pages = new();
    private readonly ConcurrentDictionary<Uri, ImageFetchOutcome> _images = new();
    private readonly ConcurrentDictionary<Uri, TaskCompletionSource> _holds = new();
    private readonly ConcurrentDictionary<Uri, TaskCompletionSource> _imageHolds = new();
    private readonly ConcurrentDictionary<Uri, int> _pageRequests = new();
    private readonly ConcurrentDictionary<Uri, int> _imageRequests = new();

    public Uri CreateUrl(string name = "pancakes") =>
        new($"https://recipes.example/{Guid.NewGuid():N}/{name}");

    public void Serve(Uri url, FetchedPage page) => _pages[url] = PageFetchOutcome.Fetched(page);

    public void ServeHtml(Uri url, string html) =>
        Serve(url, new FetchedPage(System.Text.Encoding.UTF8.GetBytes(html), url, "text/html"));

    public void Refuse(Uri url, ImportFailure failure) =>
        _pages[url] = PageFetchOutcome.Failed(failure);

    public void ServeImage(Uri url, byte[] content, string? contentType = "image/jpeg") =>
        _images[url] = ImageFetchOutcome.Fetched(new FetchedImage(content, url, contentType));

    public void RefuseImage(Uri url, ImportFailure failure) =>
        _images[url] = ImageFetchOutcome.Failed(failure);

    /// <summary>Holds the page's fetch until the returned action is called, so a test sees the import while it waits.</summary>
    public Action Hold(Uri url) => HoldIn(_holds, url);

    public Action HoldImage(Uri url) => HoldIn(_imageHolds, url);

    public int CountPageRequests(Uri url) => _pageRequests.GetValueOrDefault(url);

    public int CountImageRequests(Uri url) => _imageRequests.GetValueOrDefault(url);

    public async Task<PageFetchOutcome> FetchAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        _pageRequests.AddOrUpdate(url, 1, (_, n) => n + 1);
        if (_holds.TryGetValue(url, out var hold))
            await hold.Task.WaitAsync(cancellationToken);
        return _pages.GetValueOrDefault(url) ?? PageFetchOutcome.Failed(ImportFailure.Unreachable);
    }

    public async Task<ImageFetchOutcome> FetchImageAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        _imageRequests.AddOrUpdate(url, 1, (_, n) => n + 1);
        if (_imageHolds.TryGetValue(url, out var hold))
            await hold.Task.WaitAsync(cancellationToken);
        return _images.GetValueOrDefault(url)
            ?? ImageFetchOutcome.Failed(ImportFailure.Unreachable);
    }

    private static Action HoldIn(ConcurrentDictionary<Uri, TaskCompletionSource> holds, Uri url)
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        holds[url] = hold;
        return () => hold.TrySetResult();
    }
}
