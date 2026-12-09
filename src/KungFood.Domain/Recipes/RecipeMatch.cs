namespace KungFood.Domain.Recipes;

/// <summary>
/// Where a search matched a recipe: the whole ingredient line, or a snippet of at most
/// <see cref="RecipeSnippet.MaxLength"/> characters of the step or note.
/// </summary>
public sealed record RecipeMatch(RecipeMatchKind Kind, string Text);
