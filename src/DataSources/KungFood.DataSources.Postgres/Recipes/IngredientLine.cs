using System.Numerics;

namespace KungFood.DataSources.Postgres.Recipes;

public sealed class IngredientLine
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid GroupId { get; set; }

    public int Position { get; set; }

    public string Text { get; set; } = "";

    public BigInteger? QuantityNumerator { get; set; }

    public BigInteger? QuantityDenominator { get; set; }

    public BigInteger? QuantityToNumerator { get; set; }

    public BigInteger? QuantityToDenominator { get; set; }

    public string? Unit { get; set; }

    public string? Food { get; set; }

    public string? Note { get; set; }

    public Guid? SubRecipeId { get; set; }
}
