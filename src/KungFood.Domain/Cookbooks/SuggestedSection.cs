namespace KungFood.Domain.Cookbooks;

/// <summary>
/// Recipes to put in a section: one the cookbook has (<paramref name="SectionId"/>, with its own name) or a new one (no id).
/// <paramref name="RecipeIds"/> are in the cookbook's order and go at the end of the section.
/// </summary>
public sealed record SuggestedSection(Guid? SectionId, string Name, IReadOnlyList<Guid> RecipeIds);
