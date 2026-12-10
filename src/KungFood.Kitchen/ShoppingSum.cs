namespace KungFood.Kitchen;

/// <summary>
/// Adds up the lines that want one food ([ADR 0048](../../doc/decisions/0048-shopping-list.md)). Pure and exact: no IO, no model, no rounding.
/// </summary>
/// <remarks>
/// A line with no amount or "to taste" adds nothing. When every amount is in one dimension (mass, volume or count) they add exactly:
/// in their own unit when they all share it, otherwise in grams or millilitres; a range adds low to low and high to high. When the
/// dimensions differ and every amount is a stated weight or <see cref="FoodWeigher"/> can weigh it from the food's portions, the result
/// is one total in grams, marked as an estimate. Otherwise there is one exact sum per dimension.
/// </remarks>
public static class ShoppingSum
{
    public static ShoppingAmount Of(
        IReadOnlyList<ShoppingLine> lines,
        IReadOnlyList<WeightPortion> portions,
        string? unsizedCount = null
    )
    {
        List<(Quantity Quantity, string Text)> stated =
        [
            .. lines
                .Where(l => l.Quantity is { Kind: not QuantityKind.ToTaste })
                .Select(l => (l.Quantity!, l.Text)),
        ];
        var dimensions = stated
            .Select(s => s.Quantity.Dimension)
            .Distinct()
            .OrderBy(Order)
            .ToList();
        if (dimensions.Count == 0)
            return new ShoppingAmount([], false);
        if (dimensions.Count == 1)
            return new ShoppingAmount([Total(stated.Select(s => s.Quantity))], false);

        var weights = stated
            .Select(s => FoodWeigher.Weigh(s.Quantity, s.Text, portions, unsizedCount))
            .ToList();
        if (weights.All(w => w is not null))
            return new ShoppingAmount([Grams(weights!)], true);

        return new ShoppingAmount(
            [
                .. dimensions.Select(d =>
                    Total(stated.Where(s => s.Quantity.Dimension == d).Select(s => s.Quantity))
                ),
            ],
            false
        );
    }

    private static int Order(Dimension dimension) =>
        dimension switch
        {
            Dimension.Mass => 0,
            Dimension.Volume => 1,
            Dimension.Count => 2,
            _ => 3 + (int)dimension,
        };

    private static Quantity Grams(IEnumerable<FoodWeight?> weights)
    {
        var all = weights.Select(w => w!).ToList();
        var lo = all.Aggregate(Rational.Zero, (sum, w) => sum + w.Grams);
        var hi = all.Aggregate(Rational.Zero, (sum, w) => sum + (w.GramsTo ?? w.Grams));
        return all.Any(w => w.GramsTo is not null)
            ? Quantity.Range(lo, hi, Unit.Gram)
            : Quantity.Exact(lo, Unit.Gram);
    }

    private static Quantity Total(IEnumerable<Quantity> quantities)
    {
        var all = quantities.ToList();
        var first = all[0].Unit;
        var unit = all.All(q => q.Unit == first)
            ? first
            : first!.Dimension switch
            {
                Dimension.Mass => Unit.Gram,
                Dimension.Volume => Unit.Milliliter,
                _ => first,
            };
        var converted =
            unit is null || all.All(q => q.Unit == unit)
                ? all
                : [.. all.Select(q => q.ConvertTo(unit))];
        var lo = converted.Aggregate(Rational.Zero, (sum, q) => sum + q.Lo);
        var hi = converted.Aggregate(Rational.Zero, (sum, q) => sum + (q.Hi ?? q.Lo));
        return converted.Any(q => q.Kind == QuantityKind.Range)
            ? Quantity.Range(lo, hi, unit)
            : Quantity.Exact(lo, unit);
    }
}
