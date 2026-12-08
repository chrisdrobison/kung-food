using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// Answers from a script and can be held, so a spec sees an import while its fetch is still waiting.
public sealed class FakePageFetcher : IPageFetcher
{
    private readonly object _gate = new();
    private readonly Dictionary<Uri, PageFetchOutcome> _script = [];
    private readonly List<Uri> _requested = [];
    private TaskCompletionSource? _hold;

    public IReadOnlyList<Uri> Requested
    {
        get
        {
            lock (_gate)
                return [.. _requested];
        }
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
}
