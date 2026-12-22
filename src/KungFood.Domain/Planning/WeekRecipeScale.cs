using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>A recipe to put on the shopping list from a week, at the exact sum of the scales of the meals that plan it.</summary>
public sealed record WeekRecipeScale(Guid RecipeId, Rational Scale);
