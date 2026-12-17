namespace KungFood.Contracts;

/// <summary>A comment to add to a recipe in a cookbook.</summary>
/// <param name="Text">What to say: 1 to 1000 characters once trimmed. Line breaks are kept and nothing is read as markup.</param>
public sealed record NewRecipeComment(string? Text);
