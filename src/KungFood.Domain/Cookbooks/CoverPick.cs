namespace KungFood.Domain.Cookbooks;

/// <summary>The recipe a cookbook's picture comes from, and whether a member chose it.</summary>
public sealed record CoverPick(Guid RecipeId, bool Chosen);
