namespace KungFood.Domain.RecipeComments;

/// <summary>A comment as the caller reads it. A name is null when the account or the household is gone.</summary>
public sealed record RecipeCommentView(
    RecipeComment Comment,
    string? WriterName,
    string? HouseholdName,
    bool CanDelete
);
