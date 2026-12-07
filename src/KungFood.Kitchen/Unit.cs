namespace KungFood.Kitchen;

/// <param name="ToBase">Exact factor to the base unit of the dimension: mL for volume, g for mass.</param>
public sealed record Unit(string Code, Dimension Dimension, UnitSystem System, Rational ToBase)
{
    // 1 US gallon is 231 cubic inches and 1 inch is 2.54 cm, so 231 * 16.387064 mL.
    private static readonly Rational GallonMl = new(3785411784, 1_000_000);
    private static readonly Rational PoundG = new(45359237, 100_000);

    public static readonly Unit Gallon = new("gal", Dimension.Volume, UnitSystem.Us, GallonMl);
    public static readonly Unit Quart = new("qt", Dimension.Volume, UnitSystem.Us, GallonMl / 4);
    public static readonly Unit Pint = new("pt", Dimension.Volume, UnitSystem.Us, GallonMl / 8);
    public static readonly Unit Cup = new("cup", Dimension.Volume, UnitSystem.Us, GallonMl / 16);
    public static readonly Unit FluidOunce = new(
        "floz",
        Dimension.Volume,
        UnitSystem.Us,
        GallonMl / 128
    );
    public static readonly Unit Tablespoon = new(
        "tbsp",
        Dimension.Volume,
        UnitSystem.Us,
        GallonMl / 256
    );
    public static readonly Unit Teaspoon = new(
        "tsp",
        Dimension.Volume,
        UnitSystem.Us,
        GallonMl / 768
    );
    public static readonly Unit UsLegalCup = new(
        "cup-us-legal",
        Dimension.Volume,
        UnitSystem.Us,
        240
    );

    public static readonly Unit Milliliter = new("ml", Dimension.Volume, UnitSystem.Metric, 1);
    public static readonly Unit Liter = new("l", Dimension.Volume, UnitSystem.Metric, 1000);
    public static readonly Unit MetricCup = new(
        "cup-metric",
        Dimension.Volume,
        UnitSystem.Metric,
        250
    );

    public static readonly Unit Gram = new("g", Dimension.Mass, UnitSystem.Metric, 1);
    public static readonly Unit Kilogram = new("kg", Dimension.Mass, UnitSystem.Metric, 1000);
    public static readonly Unit Ounce = new("oz", Dimension.Mass, UnitSystem.Us, PoundG / 16);
    public static readonly Unit Pound = new("lb", Dimension.Mass, UnitSystem.Us, PoundG);

    public static IReadOnlyList<Unit> All { get; } =
    [
        Teaspoon,
        Tablespoon,
        FluidOunce,
        Cup,
        Pint,
        Quart,
        Gallon,
        UsLegalCup,
        Milliliter,
        Liter,
        MetricCup,
        Gram,
        Kilogram,
        Ounce,
        Pound,
    ];

    private static readonly Dictionary<string, Unit> ByCode = All.ToDictionary(
        u => u.Code,
        StringComparer.Ordinal
    );

    public static Unit? Find(string code) => ByCode.GetValueOrDefault(code);
}
