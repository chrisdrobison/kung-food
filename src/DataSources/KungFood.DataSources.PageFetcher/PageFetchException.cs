using KungFood.Domain.Imports;

namespace KungFood.DataSources.PageFetcher;

/// <summary>Ends a fetch inside the adapter with the reason that goes back to the import. It never leaves the adapter.</summary>
internal sealed class PageFetchException(ImportFailure failure) : Exception(failure.ToString())
{
    public ImportFailure Failure { get; } = failure;
}
