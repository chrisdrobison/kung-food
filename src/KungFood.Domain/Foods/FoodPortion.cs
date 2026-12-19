using KungFood.Kitchen;

namespace KungFood.Domain.Foods;

/// <summary>
/// What an amount of a food weighs: <paramref name="Amount"/> of the <paramref name="Measure"/> (cup, tbsp, tsp, floz, a size such as
/// <c>large</c>, or a piece such as <c>clove</c>), optionally prepared as <paramref name="Preparation"/> (<c>chopped</c>), is
/// <paramref name="Grams"/>, exactly. The lists of measures and preparations are <see cref="PortionMeasures"/> and
/// <see cref="PortionPreparations"/>.
/// </summary>
public sealed record FoodPortion(
    string Measure,
    string? Preparation,
    Rational Amount,
    Rational Grams,
    PortionSource Source
)
{
    public WeightPortion ToWeightPortion() =>
        new(
            Measure,
            Preparation,
            Amount,
            Grams,
            Source == PortionSource.Household ? WeightSource.Household : WeightSource.Usda
        );

    public static FoodPortion From(WeightPortion portion) =>
        new(
            portion.Measure,
            portion.Preparation,
            portion.Amount,
            portion.Grams,
            portion.Source == WeightSource.Household ? PortionSource.Household : PortionSource.Usda
        );
}
