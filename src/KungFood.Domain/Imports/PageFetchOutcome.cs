using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>Either the page that was fetched or the reason it was not.</summary>
public sealed record PageFetchOutcome
{
    private PageFetchOutcome(FetchedPage? page, ImportFailure? failure)
    {
        Page = page;
        Failure = failure;
    }

    public FetchedPage? Page { get; }

    public ImportFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    [MemberNotNullWhen(false, nameof(Page))]
    public bool IsFailed => Failure is not null;

    public static PageFetchOutcome Fetched(FetchedPage page) => new(page, null);

    public static PageFetchOutcome Failed(ImportFailure failure) => new(null, failure);
}
