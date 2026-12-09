namespace KungFood.Contracts;

/// <summary>A recipe the household already had when the draft was made that the import looks like.</summary>
/// <param name="RecipeId">The existing recipe. It may have been removed since.</param>
/// <param name="Title">The recipe's title when the draft was made.</param>
/// <param name="Reason">Why the import looks like it.</param>
public sealed record ImportDuplicateDetail(
    Guid RecipeId,
    string Title,
    ImportDuplicateReason Reason
);
