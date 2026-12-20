namespace KungFood.DataSources.Postgres.Pantry;

/// <summary>The catalogue food a household confirmed for a barcode. The food is not a foreign key, as for a stock.</summary>
public sealed class PantryBarcode
{
    public Guid HouseholdId { get; set; }

    public string Barcode { get; set; } = "";

    public string FoodId { get; set; } = "";
}
