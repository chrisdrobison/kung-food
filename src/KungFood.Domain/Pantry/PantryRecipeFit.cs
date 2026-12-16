namespace KungFood.Domain.Pantry;

/// <summary>
/// What one recipe needs from the store: the names of its missing foods, the names of those that have a substitute and how many of its
/// lines the catalogue does not know. <paramref name="UseSoon"/> are its foods due soon in the pantry.
/// </summary>
public sealed record PantryRecipeFit(
    Guid RecipeId,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Substituted,
    int Unrecognised,
    IReadOnlyList<FoodDueSoon> UseSoon
);
