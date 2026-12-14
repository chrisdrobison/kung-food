using KungFood.Domain.Eaters;

namespace KungFood.Domain.Planning;

/// <summary>A meal someone else chose, to check: its day, its recipe and the eaters of the meal.</summary>
public sealed record PlanCheckMeal(DateOnly Day, Guid RecipeId, IReadOnlyList<Eater> Eaters);
