namespace KungFood.Contracts;

/// <summary>A recipe found in a document that holds several.</summary>
/// <param name="Index">The recipe's place in the document, from 0. Choose it by this number.</param>
/// <param name="Title">The recipe's title as the document gives it.</param>
/// <param name="IngredientLines">How many ingredient lines it has.</param>
/// <param name="Steps">How many steps it has.</param>
/// <param name="Preview">Its first three ingredient lines.</param>
public sealed record FoundRecipeDetail(
    int Index,
    string Title,
    int IngredientLines,
    int Steps,
    IReadOnlyList<string> Preview
);
