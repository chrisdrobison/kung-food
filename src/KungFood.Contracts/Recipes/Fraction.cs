namespace KungFood.Contracts;

/// <summary>An exact amount as a fraction, so 1/3 stays 1/3.</summary>
/// <param name="Numerator">The top, 0 or more.</param>
/// <param name="Denominator">The bottom, above 0.</param>
public sealed record Fraction(long Numerator, long Denominator);
