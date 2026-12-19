namespace KungFood.Kitchen;

/// <summary>Where the weight of a portion comes from.</summary>
public enum WeightSource
{
    /// <summary>USDA's average for the food.</summary>
    Usda,

    /// <summary>The household's own measurement ([ADR 0130](../../doc/decisions/0130-household-food-weights.md)).</summary>
    Household,
}
