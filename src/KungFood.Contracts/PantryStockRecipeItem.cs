namespace KungFood.Contracts;

/// <summary>A recipe that uses a pantry item, and what it needs from the store.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's title.</param>
/// <param name="Photo">The recipe's photo, or null when it has none.</param>
/// <param name="TotalMinutes">The total time, or when there is none but both parts are given, their sum.</param>
/// <param name="Missing">The names of the foods to buy, each once, in recipe order.</param>
/// <param name="Substituted">The names of the foods to buy that something on hand can stand in for, each once, in recipe order.</param>
/// <param name="Unrecognised">How many lines the food catalogue does not know; each is one more thing to buy.</param>
public sealed record PantryStockRecipeItem(
    Guid Id,
    string Title,
    RecipePhotoDetail? Photo,
    int? TotalMinutes,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Substituted,
    int Unrecognised
);
