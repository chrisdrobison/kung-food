using System.Numerics;

namespace KungFood.DataSources.Postgres.Shopping;

/// <summary>
/// What one ingredient line added to an item. The amount and the scale are exact fractions. The recipe is not a foreign key: the
/// contribution outlives the recipe and keeps its title.
/// </summary>
public sealed class ShoppingContribution
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid ItemId { get; set; }

    public int Position { get; set; }

    public Guid? RecipeId { get; set; }

    public string? RecipeTitle { get; set; }

    public string LineText { get; set; } = "";

    public BigInteger? QuantityNumerator { get; set; }

    public BigInteger? QuantityDenominator { get; set; }

    public BigInteger? QuantityToNumerator { get; set; }

    public BigInteger? QuantityToDenominator { get; set; }

    public string? Unit { get; set; }

    public BigInteger ScaleNumerator { get; set; }

    public BigInteger ScaleDenominator { get; set; }
}
