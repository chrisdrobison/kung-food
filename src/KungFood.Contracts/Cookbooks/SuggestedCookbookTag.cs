namespace KungFood.Contracts;

/// <summary>A tag suggested for some recipes of a cookbook.</summary>
/// <param name="Label">The tag, in the household's spelling when it has the tag.</param>
/// <param name="IsNew">Whether no recipe of the household has the tag.</param>
/// <param name="Recipes">The recipes it is suggested for, in the cookbook's order. None has it already.</param>
public sealed record SuggestedCookbookTag(
    string Label,
    bool IsNew,
    IReadOnlyList<SuggestedTagRecipe> Recipes
);
