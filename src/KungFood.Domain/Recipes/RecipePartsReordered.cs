namespace KungFood.Domain.Recipes;

/// <summary>Parts that stayed in the recipe changed their order. <paramref name="GroupId"/> names the group for lines and steps.</summary>
public sealed record RecipePartsReordered(RecipePart Part, Guid? GroupId, string? GroupName)
    : RecipeChange;
