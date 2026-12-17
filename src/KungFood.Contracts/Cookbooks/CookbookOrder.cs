namespace KungFood.Contracts;

/// <summary>The order a cookbook's recipes and sections are to be in.</summary>
/// <param name="RecipeIds">The recipes in no section, first to last.</param>
/// <param name="Sections">Each section the cookbook has, in order, with its recipes. Absent means none, which a cookbook that has sections refuses.</param>
/// <remarks>Every recipe and every section the cookbook holds must be there exactly once. Anything else is refused.</remarks>
public sealed record CookbookOrder(
    IReadOnlyList<Guid>? RecipeIds,
    IReadOnlyList<CookbookOrderSection>? Sections = null
);
