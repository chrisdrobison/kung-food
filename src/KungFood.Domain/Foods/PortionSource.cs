namespace KungFood.Domain.Foods;

/// <summary>Where a food portion's weight comes from.</summary>
public enum PortionSource
{
    /// <summary>USDA FoodData Central, SR Legacy: public-domain averages, read by the food-weights tool.</summary>
    Usda,

    /// <summary>The household's own measurement, which replaces USDA's for that household ([ADR 0130](../../../doc/decisions/0130-household-food-weights.md)).</summary>
    Household,
}
