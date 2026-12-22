namespace KungFood.Domain.Imports;

/// <summary>What a model copied from a page's readable text for the parts the structured data lacked. A part not on the page is null or empty.</summary>
public sealed record ModelRecipeAnswer(
    string? Title,
    IReadOnlyList<PageGapsIngredientGroup>? Ingredients,
    IReadOnlyList<PageGapsStepGroup>? Steps
);
