namespace KungFood.Contracts;

/// <summary>What the household's recipes need from the store.</summary>
/// <param name="Stocked">Whether the pantry has any food on hand. When it has none, no recipe is listed.</param>
/// <param name="Recipes">Every recipe that has ingredient lines, in no set order.</param>
public sealed record RecipePantryFitsDetail(
    bool Stocked,
    IReadOnlyList<RecipePantryFitItem> Recipes
);
