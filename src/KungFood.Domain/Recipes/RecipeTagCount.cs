namespace KungFood.Domain.Recipes;

/// <summary>A tag in use in a household: <paramref name="Label"/> is the spelling on its most recently created recipe, <paramref name="Count"/> how many recipes have it.</summary>
public sealed record RecipeTagCount(string Label, int Count);
