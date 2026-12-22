namespace KungFood.Domain.Planning;

/// <summary>One wish for the week the solver keeps.</summary>
/// <param name="Meal">The kind of meal wished for, for a nights or day preference.</param>
/// <param name="Min">For a nights preference, the fewest meals of the kind.</param>
/// <param name="Max">For a nights preference, the most meals of the kind.</param>
/// <param name="Day">For a day preference, the day whose pick is of the kind.</param>
/// <param name="FoodId">For a food preference, the catalogue food to use or avoid.</param>
/// <param name="FoodName">The name of that food, for people.</param>
public sealed record WeekPreference(
    PreferenceKind Kind,
    MealKind? Meal = null,
    int Min = 0,
    int? Max = null,
    DateOnly? Day = null,
    string? FoodId = null,
    string? FoodName = null
);
