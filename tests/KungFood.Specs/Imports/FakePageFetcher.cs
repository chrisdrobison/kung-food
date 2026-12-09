using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// Answers from a script and can be held, so a spec sees an import while its fetch is still waiting.
public sealed class FakePageFetcher : IPageFetcher
{
    private readonly object _gate = new();
    private readonly Dictionary<Uri, PageFetchOutcome> _script = [];
    private readonly List<Uri> _requested = [];
    private readonly Dictionary<Uri, ImageFetchOutcome> _images = [];
    private readonly List<Uri> _imagesRequested = [];
    private TaskCompletionSource? _hold;
    private TaskCompletionSource? _holdImages;

    public IReadOnlyList<Uri> Requested
    {
        get
        {
            lock (_gate)
                return [.. _requested];
        }
    }

    public IReadOnlyList<Uri> ImagesRequested
    {
        get
        {
            lock (_gate)
                return [.. _imagesRequested];
        }
    }

    public void ServeImage(Uri url, byte[] content, string? contentType = "image/jpeg") =>
        _images[url] = ImageFetchOutcome.Fetched(new FetchedImage(content, url, contentType));

    public void RefuseImage(Uri url, ImportFailure failure) =>
        _images[url] = ImageFetchOutcome.Failed(failure);

    // Holds image fetches only, so a spec sees an import whose draft is ready while its photo is still being fetched.
    public Action HoldImages()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _holdImages = hold;
        return () => hold.TrySetResult();
    }

    public void Serve(Uri url, FetchedPage page) => _script[url] = PageFetchOutcome.Fetched(page);

    public void Refuse(Uri url, ImportFailure failure) =>
        _script[url] = PageFetchOutcome.Failed(failure);

    public Action Hold()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _hold = hold;
        return () => hold.TrySetResult();
    }

    public async Task<PageFetchOutcome> FetchAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            _requested.Add(url);
        if (_hold is { } hold)
            await hold.Task.WaitAsync(cancellationToken);
        return _script.GetValueOrDefault(url) ?? PageFetchOutcome.Failed(ImportFailure.Unreachable);
    }

    public async Task<ImageFetchOutcome> FetchImageAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            _imagesRequested.Add(url);
        if (_holdImages is { } hold)
            await hold.Task.WaitAsync(cancellationToken);
        return _images.GetValueOrDefault(url)
            ?? ImageFetchOutcome.Failed(ImportFailure.Unreachable);
    }
}
