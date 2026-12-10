namespace KungFood.Contracts;

/// <summary>A cookbook a recipe is in.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
public sealed record RecipeCookbookItem(Guid Id, string Name);
