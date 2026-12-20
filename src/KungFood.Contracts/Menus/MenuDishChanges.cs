namespace KungFood.Contracts;

/// <summary>What a dish's scale becomes.</summary>
/// <param name="Scale">The factor the recipe is cooked at, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
public sealed record MenuDishChanges(Fraction? Scale = null);
