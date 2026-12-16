using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a recipe asks of the pantry: <paramref name="Counted"/> are its distinct foods that people list (not the categories in
/// <see cref="WeekProposalScoring.NeverToBuy"/>), <paramref name="ToBuy"/> the names of those not on hand and
/// <paramref name="Unrecognised"/> the lines the catalogue does not know, each one more thing to buy.
/// </summary>
public sealed record PantryFit(int Counted, IReadOnlyList<string> ToBuy, int Unrecognised)
{
    public static readonly PantryFit None = new(0, [], 0);

    public int Buying => ToBuy.Count + Unrecognised;

    public static PantryFit Of(
        IReadOnlyList<LineFood> lines,
        int unrecognised,
        IReadOnlySet<string> onHand
    )
    {
        var counted = lines
            .Select(l => l.Food)
            .Where(f => !WeekProposalScoring.NeverToBuy.Contains(f.Category))
            .GroupBy(f => f.Id)
            .Select(g => g.First())
            .ToList();
        return new PantryFit(
            counted.Count,
            [.. counted.Where(f => !onHand.Contains(f.Id)).Select(f => f.Name)],
            unrecognised
        );
    }

    /// <summary>The words for the pick, or null when they would not be true or helpful.</summary>
    public string? Words()
    {
        if (Unrecognised > 0 || Counted == 0 || ToBuy.Count > WeekProposalReasons.PantryNamesMax)
            return null;
        if (ToBuy.Count == 0)
            return "Pantry has the main foods";
        return Counted > ToBuy.Count
            ? $"Pantry has all but {WeekProposalReasons.Foods(ToBuy)}"
            : null;
    }
}
