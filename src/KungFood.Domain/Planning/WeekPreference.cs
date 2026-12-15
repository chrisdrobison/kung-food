namespace KungFood.Domain.Planning;

/// <summary>
/// One wish for the week the solver keeps. <see cref="PreferenceKind.Nights"/>: between <paramref name="Min"/> and
/// <paramref name="Max"/> meals of <paramref name="Meal"/>. <see cref="PreferenceKind.Day"/>: the pick of <paramref name="Day"/> is of
/// that kind. <see cref="PreferenceKind.UseFood"/> and <see cref="PreferenceKind.AvoidFood"/>: recipes that use, or never use, the
/// catalogue food <paramref name="FoodId"/>, which <paramref name="FoodName"/> names for people.
/// </summary>
public sealed record WeekPreference(
    PreferenceKind Kind,
    MealKind? Meal = null,
    int Min = 0,
    int? Max = null,
    DateOnly? Day = null,
    string? FoodId = null,
    string? FoodName = null
);
