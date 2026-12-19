namespace KungFood.DataSources.Postgres.Foods;

/// <summary>What one measure of a catalogue food weighs in a household's kitchen. The food is not a foreign key: the catalogue is shared and may change under it.</summary>
public sealed class HouseholdFoodWeight
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string FoodId { get; set; } = "";

    public string Measure { get; set; } = "";

    public string? Preparation { get; set; }

    public decimal Grams { get; set; }
}
