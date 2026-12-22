using System.Numerics;

namespace KungFood.Kitchen;

internal static class RationalRounding
{
    public static BigInteger Floor(Rational value)
    {
        var quotient = BigInteger.DivRem(value.Numerator, value.Denominator, out var remainder);
        return remainder.Sign < 0 ? quotient - 1 : quotient;
    }

    public static BigInteger Ceiling(Rational value) =>
        -Floor(new Rational(-value.Numerator, value.Denominator));

    /// <summary>The multiple of <paramref name="step"/> nearest the value; halfway rounds up.</summary>
    public static Rational RoundToNearest(Rational value, Rational step) =>
        new Rational(Floor(value / step + new Rational(1, 2))) * step;

    public static bool IsMultipleOf(Rational value, Rational step) =>
        (value / step).Denominator.IsOne;
}
