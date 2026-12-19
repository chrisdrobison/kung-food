namespace KungFood.Contracts;

/// <summary>A weight the household keeps for one measure of a food.</summary>
/// <param name="FoodId">The catalogue food's id.</param>
/// <param name="Measure">The measure.</param>
/// <param name="Preparation">The preparation, or null.</param>
/// <param name="Grams">The grams for one of the measure, as a plain decimal.</param>
public sealed record HouseholdFoodWeightDetail(
    string FoodId,
    string Measure,
    string? Preparation,
    string Grams
);
