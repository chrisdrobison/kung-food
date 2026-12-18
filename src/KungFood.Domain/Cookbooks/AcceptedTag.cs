namespace KungFood.Domain.Cookbooks;

/// <summary>A tag the member accepted and the recipes to put it on.</summary>
public sealed record AcceptedTag(string Label, IReadOnlyList<Guid> RecipeIds);
