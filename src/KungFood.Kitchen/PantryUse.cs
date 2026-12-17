namespace KungFood.Kitchen;

/// <summary>
/// What a recipe takes from a stock with an exact amount ([ADR 0104](../../doc/decisions/0104-what-is-left-after-cooking.md)). Pure and
/// exact: no IO, no model, no floating point.
/// </summary>
/// <remarks>
/// Each line that states an amount counts its low end, in the stock's own unit. The same dimension is converted exactly. Otherwise the
/// line is weighed by <see cref="FoodWeigher"/> and, for a stock kept by volume, takes the same share of the stock's own weight; the
/// result is then an estimate. A stock kept as a plain count takes only a counted line, and not one counted in parts of the item. When
/// a line that states an amount cannot be worked out, or none does, there is no answer. What is left is exact unless its denominator is
/// above 1000, then the nearest thousandth.
/// </remarks>
public static class PantryUse
{
    private const int ExactDenominatorMax = 1000;

    private static readonly HashSet<string> PartsOfAnItem =
    [
        "clove",
        "stick",
        "slice",
        "piece",
        "leaf",
        "sprig",
        "stalk",
        "pod",
    ];

    public static PantryUseAmount? Of(
        Quantity held,
        IReadOnlyList<ShoppingLine> lines,
        IReadOnlyList<WeightPortion> portions,
        string? unsizedCount = null
    )
    {
        var stated = lines.Where(l => l.Quantity is { Kind: not QuantityKind.ToTaste }).ToList();
        if (stated.Count == 0)
            return null;

        var used = Rational.Zero;
        var estimate = false;
        FoodWeight? heldWeight = null;
        foreach (var line in stated)
        {
            var quantity = line.Quantity!;
            if (held.Unit is null)
            {
                if (
                    quantity.Dimension != Dimension.Count
                    || LineReader.Read(line.Text).Piece is { } piece
                        && PartsOfAnItem.Contains(piece)
                )
                    return null;
                used += quantity.Lo;
            }
            else if (quantity.Dimension == held.Dimension)
                used += quantity.ConvertTo(held.Unit).Lo;
            else
            {
                if (
                    FoodWeigher.Weigh(quantity, line.Text, portions, unsizedCount) is not { } weight
                )
                    return null;
                estimate |= weight.Estimated;
                if (held.Dimension == Dimension.Mass)
                    used += Quantity.Exact(weight.Grams, Unit.Gram).ConvertTo(held.Unit).Lo;
                else
                {
                    heldWeight ??= FoodWeigher.Weigh(held, null, portions, unsizedCount);
                    if (heldWeight is not { } whole || whole.Grams.Sign <= 0)
                        return null;
                    estimate = true;
                    used += weight.Grams / whole.Grams * held.Lo;
                }
            }
        }

        return new PantryUseAmount(used, Left(held.Lo - used), estimate);
    }

    /// <summary>The amount as it is when its denominator is at most 1000, else to the nearest thousandth.</summary>
    public static Rational Rounded(Rational amount) =>
        amount.Denominator > ExactDenominatorMax
            ? RationalRounding.Nearest(amount, new Rational(1, 1000))
            : amount;

    private static Rational Left(Rational left) => left.Sign <= 0 ? Rational.Zero : Rounded(left);
}
