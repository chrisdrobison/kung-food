namespace KungFood.Domain.Cookbooks;

/// <summary>A tag to put on recipes of a cookbook. <paramref name="IsNew"/> when the household has no recipe with it. The recipes are in the cookbook's order.</summary>
public sealed record SuggestedTag(
    string Label,
    bool IsNew,
    IReadOnlyList<SuggestedTagRecipe> Recipes
);
