using KungFood.Kitchen;

namespace KungFood.Domain.Foods;

/// <summary>
/// What one <paramref name="Measure"/> of a food weighs in a household's own kitchen, in <paramref name="Grams"/>, exactly: one cup of
/// flour, or one large egg. Kept per household ([ADR 0130](../../../doc/decisions/0130-household-food-weights.md)).
/// </summary>
public sealed record HouseholdFoodWeight(
    string FoodId,
    string Measure,
    string? Preparation,
    Rational Grams
)
{
    public WeightPortion ToWeightPortion() =>
        new(Measure, Preparation, Rational.One, Grams, WeightSource.Household);
}
