namespace KungFood.Kitchen;

/// <summary>A recipe's yield amount, or its range, after scaling. Exact: rounding happens only in <see cref="ServingsScale.FormatYield"/>.</summary>
public sealed record ScaledYield(Rational Amount, Rational? AmountTo);
