using KungFood.Domain.Foods;

namespace KungFood.DataSources.Postgres.Foods;

/// <summary>What an amount of a catalogue food weighs, in the order the seed gives them. Reference data: no household, no row-level security.</summary>
public sealed class FoodPortion
{
    public string FoodId { get; set; } = "";

    public int Position { get; set; }

    public string Measure { get; set; } = "";

    public string? Preparation { get; set; }

    public decimal Amount { get; set; }

    public decimal Grams { get; set; }

    public PortionSource Source { get; set; }
}
