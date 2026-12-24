using System.Numerics;

namespace KungFood.DataSources.Postgres.Shopping;

/// <summary>One thing to buy. The food is not a foreign key: the catalogue is shared and may change under the list.</summary>
public sealed class ShoppingItem
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string? FoodId { get; set; }

    public string Text { get; set; } = "";

    public bool Checked { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    public int Position { get; set; }

    public BigInteger? AmountNumerator { get; set; }

    public BigInteger? AmountDenominator { get; set; }

    public BigInteger? AmountToNumerator { get; set; }

    public BigInteger? AmountToDenominator { get; set; }

    public string? AmountUnit { get; set; }
}
