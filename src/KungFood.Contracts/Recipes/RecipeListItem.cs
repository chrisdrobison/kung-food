namespace KungFood.Contracts;

/// <summary>One recipe in a list.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
public sealed record RecipeListItem(Guid Id, string Title, DateTimeOffset CreatedAt);
