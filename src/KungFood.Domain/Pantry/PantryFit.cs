using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What a recipe asks of the pantry: <paramref name="Counted"/> are its distinct foods that people list (not the staples in
/// <see cref="PantryRules.NeverToBuy"/>, unless the pantry lists them as out), <paramref name="ToBuy"/> the names of those not on hand
/// and <paramref name="Unrecognised"/> the lines the catalogue does not know, each one more thing to buy.
/// </summary>
public sealed record PantryFit(int Counted, IReadOnlyList<string> ToBuy, int Unrecognised)
{
    public static readonly PantryFit None = new(0, [], 0);

    public int Buying => ToBuy.Count + Unrecognised;

    public static PantryFit Assess(
        IReadOnlyList<LineFood> lines,
        int unrecognised,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock
    )
    {
        var counted = lines
            .Select(l => (l.Food, Fit: PantryRules.JudgeLineFit(l.Food, onHand, outOfStock)))
            .Where(l =>
                l.Fit == LineFit.ToBuy
                || (l.Fit == LineFit.OnHand && !PantryRules.NeverToBuy.Contains(l.Food.Category))
            )
            .GroupBy(l => l.Food.Id)
            .Select(g => g.First())
            .ToList();
        return new PantryFit(
            counted.Count,
            [.. counted.Where(l => l.Fit == LineFit.ToBuy).Select(l => l.Food.Name)],
            unrecognised
        );
    }
}
