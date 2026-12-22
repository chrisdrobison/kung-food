using System.Numerics;
using CsCheck;

namespace KungFood.Kitchen.Tests;

internal static class KitchenGenerators
{
    private static readonly Unit?[] UnitsAndCount = [.. Unit.All, null, null];

    public static Gen<Rational> Fractions { get; } =
        Gen.Frequency<Rational>(
            (
                12,
                Gen.Select(Gen.Int[0, 64], Gen.OneOf(1, 2, 3, 4, 8), (n, d) => new Rational(n, d))
            ),
            (
                4,
                Gen.Select(Gen.Int[0, 200], Gen.OneOf(5, 6, 7, 9, 10, 12, 16, 32), (n, d) =>
                    new Rational(n, d)
                )
            ),
            (3, Gen.Select(Gen.Int[1, 9], Gen.Int[100, 100_000], (n, d) => new Rational(n, d))),
            (
                3,
                Gen.Select(Gen.Long[1_000, 1_000_000_000_000], Gen.OneOf(1, 2, 3, 4, 7), (n, d) =>
                    new Rational(n, d)
                )
            ),
            (
                1,
                Gen.Select(Gen.Long[1, 1_000_000_000], Gen.Long[1, 1_000_000_000], (n, m) =>
                    new Rational(n * (BigInteger)m, 7)
                )
            ),
            (1, Gen.Const(Rational.Zero))
        );

    public static Gen<Rational> Factors { get; } =
        Gen.Frequency<Rational>(
            (
                10,
                Gen.OneOf(
                    new Rational(1, 3),
                    new Rational(1, 2),
                    new Rational(2, 3),
                    new Rational(3, 2),
                    2,
                    new Rational(5, 2),
                    3,
                    10,
                    1,
                    0
                )
            ),
            (4, Fractions)
        );

    public static Gen<Rational> Tolerances { get; } =
        Gen.Frequency<Rational>(
            (8, Gen.Const(DisplayTolerance.Default)),
            (8, Gen.Const(DisplayTolerance.Strict)),
            (1, Gen.Const(Rational.Zero)),
            (1, Gen.Const(new Rational(1, 10)))
        );

    public static Gen<UnitSystem> Views { get; } = Gen.OneOf(UnitSystem.Us, UnitSystem.Metric);

    private static readonly Gen<QuantityKind> Kinds = Gen.Frequency<QuantityKind>(
        (5, Gen.Const(QuantityKind.Exact)),
        (2, Gen.Const(QuantityKind.Approximate)),
        (3, Gen.Const(QuantityKind.Range)),
        (1, Gen.Const(QuantityKind.ToTaste))
    );

    public static Gen<Quantity> GenerateQuantities(
        Func<Unit?, bool>? unit = null,
        bool toTaste = true
    ) =>
        Gen.Select(
                Gen.OneOf([.. UnitsAndCount.Where(u => unit?.Invoke(u) ?? true)]),
                Kinds,
                Fractions,
                Fractions,
                Gen.Int[0, 2],
                Build
            )
            .Where(q => toTaste || q.Kind != QuantityKind.ToTaste);

    public static Gen<DisplayCase> GenerateScenarios(
        Func<Unit?, bool>? unit = null,
        UnitSystem? view = null,
        bool toTaste = false
    ) =>
        Gen.Select(
            GenerateQuantities(unit, toTaste),
            Factors,
            view is { } fixedView ? Gen.Const(fixedView) : Views,
            Tolerances,
            (q, f, v, t) => new DisplayCase(q, f, v, t)
        );

    public static Gen<Quantity> GenerateExactQuantities(Func<Unit?, bool>? unit = null) =>
        GenerateQuantities(unit, toTaste: false).Where(q => q.Kind == QuantityKind.Exact);

    /// <summary>Two exact amounts of one unit, the first no larger than the second, often only a hair apart.</summary>
    public static Gen<OrderedAmountPair> GenerateOrderedPairs(Func<Unit?, bool>? unit = null) =>
        Gen.Select(
            Gen.OneOf([.. UnitsAndCount.Where(u => unit?.Invoke(u) ?? true)]),
            Fractions,
            Fractions,
            Gen.OneOf(0, 1, 2, 3, 4, 8, 16, 48, 96, 192),
            Views,
            Tolerances,
            (u, a, b, nudge, view, tolerance) =>
            {
                var low = a < b ? a : b;
                var high = nudge == 0 ? (a < b ? b : a) : low + new Rational(1, nudge);
                var carry = u is null
                    ? Rational.One
                    : DisplayReading.GetViewUnit(u.Dimension, view).ToBase / u.ToBase;
                return new OrderedAmountPair(
                    Quantity.Exact(low * carry, u),
                    Quantity.Exact(high * carry, u),
                    view,
                    tolerance
                );
            }
        );

    public static Gen<ConversionCase> GenerateConversionCases() =>
        Gen.Select(
                GenerateQuantities(u => u is not null, toTaste: false),
                Gen.OneOf([.. Unit.All]),
                (q, target) => new ConversionCase(q, target)
            )
            .Where(c => c.Quantity.Unit!.Dimension == c.Target.Dimension);

    /// <summary>
    /// Amounts in the quantity's own unit, or the same sizes written in a reference unit of its dimension
    /// so that every unit reaches the sizes where display rules change.
    /// </summary>
    private static Quantity Build(
        Unit? unit,
        QuantityKind kind,
        Rational first,
        Rational second,
        int reference
    )
    {
        if (kind == QuantityKind.ToTaste)
        {
            return Quantity.ToTaste();
        }
        var carry =
            unit is null || reference == 0
                ? Rational.One
                : GetReferenceUnit(unit, reference).ToBase / unit.ToBase;
        var lo = first * carry;
        return kind switch
        {
            QuantityKind.Exact => Quantity.Exact(lo, unit),
            QuantityKind.Approximate => Quantity.Approximate(lo, unit),
            _ => Quantity.Range(lo, lo + second * carry, unit),
        };
    }

    private static Unit GetReferenceUnit(Unit unit, int reference) =>
        unit.Dimension == Dimension.Volume
            ? (reference == 1 ? Unit.Teaspoon : Unit.Milliliter)
            : (reference == 1 ? Unit.Ounce : Unit.Gram);
}
