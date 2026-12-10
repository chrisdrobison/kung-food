namespace KungFood.Domain.CookLog;

/// <summary>The newest date a recipe was cooked on.</summary>
public sealed record RecipeLastCooked(Guid RecipeId, DateOnly LastCookedOn);
