namespace KungFood.Application.Recipes;

/// <summary>A yield as given: the amount and the high end of a range as fractions, and what is counted, in words.</summary>
public sealed record YieldDraft(
    long? Numerator,
    long? Denominator,
    long? NumeratorTo,
    long? DenominatorTo,
    string? Unit
);
