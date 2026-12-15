namespace KungFood.Domain.Planning;

/// <summary>A meal of the week, planned or picked, as the week points see it.</summary>
public sealed record PlacedMeal(DateOnly Day, MealProfile Profile);
