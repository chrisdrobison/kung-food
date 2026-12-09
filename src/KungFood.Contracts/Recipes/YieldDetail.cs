namespace KungFood.Contracts;

/// <summary>What a recipe makes. With no amount it is words only and cannot drive scaling by servings.</summary>
/// <param name="Amount">The exact amount. Omitted for a yield in words only.</param>
/// <param name="AmountTo">The high end of a range such as 4 to 6. Needs an amount and must be above it.</param>
/// <param name="Unit">What is counted, in words, up to 60 characters: "servings", "cookies", "9-inch pie". Without an amount it is the whole yield.</param>
public sealed record YieldDetail(Fraction? Amount, Fraction? AmountTo, string? Unit);
