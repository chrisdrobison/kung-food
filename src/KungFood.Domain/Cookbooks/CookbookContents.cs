using KungFood.Domain.Recipes;

namespace KungFood.Domain.Cookbooks;

/// <summary>A cookbook with its recipes in the cookbook's order, as a recipe list shows them.</summary>
public sealed record CookbookContents(Cookbook Cookbook, IReadOnlyList<RecipeListing> Recipes);
