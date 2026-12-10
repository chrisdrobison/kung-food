namespace KungFood.Kitchen;

/// <summary>A weight in grams, with the high end of a range. <paramref name="Estimated"/> is false only for a weight the line states.</summary>
public sealed record FoodWeight(Rational Grams, Rational? GramsTo, bool Estimated);
