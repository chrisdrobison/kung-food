namespace KungFood.Domain.Recipes;

/// <summary>What a recipe is compared by when an import is checked for duplicates: its title, the page it came from and the food of each of its lines.</summary>
public sealed record RecipeFingerprint(
    Guid Id,
    string Title,
    Uri? SourceUrl,
    IReadOnlyList<string> Foods
);
