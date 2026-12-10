namespace KungFood.DataSources.Postgres.Foods;

/// <summary>
/// The one row that says which seed, and which matcher rules, the recipes' search documents were last built for
/// (<see cref="KungFood.Domain.Foods.FoodSeed.Hash"/>). The migrator reads and writes it; the app never does.
/// </summary>
public sealed class FoodSeedState
{
    public int Id { get; set; }

    public string Hash { get; set; } = "";

    public DateTimeOffset LoadedAt { get; set; }
}
