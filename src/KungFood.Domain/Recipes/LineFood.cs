using KungFood.Domain.Foods;

namespace KungFood.Domain.Recipes;

/// <summary>An ingredient line and the catalogue food it is about.</summary>
public sealed record LineFood(Guid LineId, Food Food);
