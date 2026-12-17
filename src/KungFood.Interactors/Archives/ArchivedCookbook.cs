namespace KungFood.Interactors.Archives;

/// <summary>A cookbook as the archive holds it: its recipes in the archive's order and the names of its sections, as typed.</summary>
internal sealed record ArchivedCookbook(
    string Name,
    string? Description,
    List<ArchivedCookbookRecipe> Recipes,
    List<string> Sections
);
