using System.Numerics;

namespace KungFood.DataSources.Postgres.Menus;

/// <summary>
/// A recipe on a menu, in place from 0 in its menu. The recipe is not a foreign key: the dish outlives the recipe and keeps its title.
/// The scale is an exact fraction.
/// </summary>
public sealed class MenuDish
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid MenuId { get; set; }

    public int Position { get; set; }

    public Guid RecipeId { get; set; }

    public string RecipeTitle { get; set; } = "";

    public BigInteger ScaleNumerator { get; set; }

    public BigInteger ScaleDenominator { get; set; }
}
