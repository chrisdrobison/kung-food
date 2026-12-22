using System.Numerics;
using KungFood.Domain.Pantry;

namespace KungFood.DataSources.Postgres.Pantry;

/// <summary>A catalogue food or an own item in a location. The food is not a foreign key: the catalogue is shared and may change under the pantry.</summary>
public sealed class PantryStock
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid LocationId { get; set; }

    public string? FoodId { get; set; }

    public string? OwnName { get; set; }

    public StockState State { get; set; }

    public BigInteger? AmountNumerator { get; set; }

    public BigInteger? AmountDenominator { get; set; }

    public string? AmountUnit { get; set; }

    public DateOnly? UseBy { get; set; }
}
