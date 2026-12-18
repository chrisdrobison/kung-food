namespace KungFood.Contracts;

/// <summary>What accepting suggested tags did.</summary>
/// <param name="Recipes">How many recipes gained a tag; a recipe that had every tag already is not counted.</param>
public sealed record CookbookTagsAdded(int Recipes);
