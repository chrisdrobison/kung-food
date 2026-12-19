namespace KungFood.Kitchen;

/// <summary>A pan by its shape and size: the diameter of a round pan, the side of a square one, or the width and length of a rectangle, in one length unit.</summary>
public sealed record Pan(PanShape Shape, Rational Width, Rational Length, PanUnit Unit)
{
    public static Pan Round(Rational diameter, PanUnit unit) =>
        new(PanShape.Round, diameter, diameter, unit);

    public static Pan Square(Rational side, PanUnit unit) => new(PanShape.Square, side, side, unit);

    public static Pan Rectangle(Rational width, Rational length, PanUnit unit) =>
        new(PanShape.Rectangle, width, length, unit);
}
