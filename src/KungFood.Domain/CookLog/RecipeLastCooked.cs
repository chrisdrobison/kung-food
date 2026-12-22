namespace KungFood.Domain.CookLog;

public sealed record RecipeLastCooked(Guid RecipeId, DateOnly LastCookedOn);
