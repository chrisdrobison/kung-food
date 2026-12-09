namespace KungFood.Domain.Imports;

/// <summary>One recipe found in a document that holds several: its place in the document, its title, how many ingredient lines and steps it has, its first ingredient lines and its own part of the text.</summary>
public sealed record FoundRecipe(
    int Index,
    string Title,
    int IngredientLines,
    int Steps,
    IReadOnlyList<string> Preview,
    string Text
);
