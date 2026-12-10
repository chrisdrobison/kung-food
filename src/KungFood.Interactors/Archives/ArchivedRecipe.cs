using KungFood.Domain.Recipes;

namespace KungFood.Interactors.Archives;

/// <summary>A recipe file read back: the recipe with new ids, and where the archive keeps its photo, if the file names one.</summary>
internal sealed record ArchivedRecipe(Recipe Recipe, string? PhotoPath);
