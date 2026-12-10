namespace KungFood.DataSources.Postgres.Foods;

/// <summary>Two stored portions are the same when what they say is the same, whatever row they are in.</summary>
internal sealed class PortionComparer : IEqualityComparer<FoodPortion>
{
    public static PortionComparer Instance { get; } = new();

    public bool Equals(FoodPortion? x, FoodPortion? y) =>
        x is not null
        && y is not null
        && x.Measure == y.Measure
        && x.Preparation == y.Preparation
        && x.Amount == y.Amount
        && x.Grams == y.Grams
        && x.Source == y.Source;

    public int GetHashCode(FoodPortion portion) =>
        HashCode.Combine(portion.Measure, portion.Preparation, portion.Amount, portion.Grams);
}
