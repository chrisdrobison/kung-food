namespace KungFood.Domain.Pantry;

/// <summary>What one recipe needs from the store: the names of its missing foods and how many of its lines the catalogue does not know.</summary>
public sealed record PantryRecipeFit(
    Guid RecipeId,
    IReadOnlyList<string> Missing,
    int Unrecognised
);
