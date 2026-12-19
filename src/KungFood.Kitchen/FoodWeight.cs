namespace KungFood.Kitchen;

/// <summary>
/// A weight in grams, with the high end of a range. <paramref name="Estimated"/> is false only for a weight the line states.
/// <paramref name="Basis"/> and <paramref name="Source"/> say which portion an estimate used; a stated weight has no basis.
/// </summary>
public sealed record FoodWeight(
    Rational Grams,
    Rational? GramsTo,
    bool Estimated,
    WeightBasis? Basis = null,
    WeightSource Source = WeightSource.Usda
);
