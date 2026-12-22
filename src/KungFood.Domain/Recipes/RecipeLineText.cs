namespace KungFood.Domain.Recipes;

/// <summary>What the catalogue matcher reads of an ingredient line, with the recipe it is in.</summary>
public sealed record RecipeLineText(
    Guid RecipeId,
    Guid LineId,
    string Text,
    string? Food,
    Guid? SubRecipeId = null
);
