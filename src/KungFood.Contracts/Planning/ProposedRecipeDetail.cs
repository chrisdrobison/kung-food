namespace KungFood.Contracts;

/// <summary>A recipe proposed for a day.</summary>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Title">The recipe's title.</param>
/// <param name="Reasons">At most three short phrases saying why it was proposed, in plain words.</param>
public sealed record ProposedRecipeDetail(
    Guid RecipeId,
    string Title,
    IReadOnlyList<string> Reasons
);
