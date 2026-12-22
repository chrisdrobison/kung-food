namespace KungFood.Kitchen.Tests;

internal sealed record DisplayCase(
    Quantity Quantity,
    Rational Factor,
    UnitSystem View,
    Rational Tolerance
)
{
    public Quantity Scaled => Quantity.Scale(Factor);

    public DisplayedQuantity Shown => QuantityDisplay.Display(Scaled, View, Tolerance);

    public override string ToString() =>
        $"{Describe(Quantity)} x {Factor} shown in {View} at tolerance {Tolerance}";

    public static string Describe(Quantity quantity) =>
        quantity.Kind == QuantityKind.ToTaste
            ? "to taste"
            : $"{quantity.Kind} {quantity.Lo}{(quantity.Hi is { } hi ? $"..{hi}" : "")} {quantity.Unit?.Code ?? "(count)"}";
}
