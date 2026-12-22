namespace KungFood.Kitchen;

/// <summary>Display rounding for counts: whole or half items, never zero for a nonzero amount.</summary>
internal static class CountDisplay
{
    private static readonly Rational Half = new(1, 2);

    public static DisplayAmount RoundCount(Rational count)
    {
        var rounded = RationalRounding.RoundToNearest(count, Half);
        if (count.Sign > 0 && rounded.Sign == 0)
        {
            rounded = Half;
        }
        return new DisplayAmount(
            DisplayForm.Measure,
            [new DisplayTerm(rounded, null)],
            rounded == count
        );
    }
}
