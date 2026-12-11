namespace KungFood.Domain.Eaters;

/// <summary>Why an eater does not eat a food. Both kinds count the same when meals are suggested; the recipe page words them differently.</summary>
public enum FoodExclusionKind
{
    Allergy,
    Avoids,
}
