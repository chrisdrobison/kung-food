namespace KungFood.Domain.Cookbooks;

/// <summary>A cookbook by id and name, as a recipe shows the cookbooks it is in.</summary>
public sealed record CookbookRef(Guid Id, string Name);
