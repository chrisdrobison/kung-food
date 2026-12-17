namespace KungFood.Kitchen;

/// <summary>
/// What a recipe takes from a stock with an exact amount, in the stock's own unit: <paramref name="Used"/> as worked out, and
/// <paramref name="Left"/> once rounded, where zero means nothing is left. <paramref name="Estimate"/> is true when a weight portion had to stand in.
/// </summary>
public sealed record PantryUseAmount(Rational Used, Rational Left, bool Estimate);
