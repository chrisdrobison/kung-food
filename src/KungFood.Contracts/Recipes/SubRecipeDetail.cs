namespace KungFood.Contracts;

/// <param name="Id">The id of the recipe the line uses.</param>
/// <param name="Title">That recipe's title now. Worked out when the recipe is read, never stored.</param>
/// <param name="Scale">The exact factor that makes that recipe produce what the line asks for, from the line's amount and the recipe's yield. Omitted when there is none. Worked out when the recipe is read, never stored.</param>
public sealed record SubRecipeDetail(Guid Id, string Title, Fraction? Scale = null);
