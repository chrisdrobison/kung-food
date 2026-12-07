namespace KungFood.Kitchen;

/// <param name="Unit">Null for a count.</param>
public sealed record DisplayTerm(Rational Amount, Unit? Unit);
