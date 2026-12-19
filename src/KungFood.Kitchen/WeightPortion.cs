namespace KungFood.Kitchen;

/// <summary>
/// What an amount of a food weighs: <paramref name="Amount"/> of the <paramref name="Measure"/> (see <see cref="PortionMeasures"/>),
/// optionally prepared as <paramref name="Preparation"/> (see <see cref="PortionPreparations"/>), weighs <paramref name="Grams"/>.
/// </summary>
public sealed record WeightPortion(
    string Measure,
    string? Preparation,
    Rational Amount,
    Rational Grams,
    WeightSource Source = WeightSource.Usda
)
{
    /// <summary>Grams for one of the measure.</summary>
    public Rational GramsPerOne => Grams / Amount;
}
