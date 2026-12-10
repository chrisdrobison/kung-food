namespace KungFood.Contracts;

/// <summary>Where a search matched a recipe.</summary>
/// <param name="Kind">The part of the recipe that matched.</param>
/// <param name="Text">The whole ingredient line, the whole tag, or a snippet of at most 120 characters of the step or note.</param>
public sealed record RecipeMatchDetail(RecipeMatchKind Kind, string Text);
