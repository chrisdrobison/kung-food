namespace KungFood.Contracts;

/// <param name="Id">The id of the recipe the line uses.</param>
/// <param name="Title">That recipe's title now. Worked out when the recipe is read, never stored.</param>
public sealed record SubRecipeDetail(Guid Id, string Title);
