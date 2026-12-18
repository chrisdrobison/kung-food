using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What the pantry says of one recipe: <paramref name="Missing"/> are the names of its foods to buy and <paramref name="Substituted"/>
/// those to buy that something on hand can stand in for, once each, in recipe order; <paramref name="Unrecognised"/> counts the lines
/// the catalogue does not know; <paramref name="Lines"/> are the fits of the lines with text; <paramref name="UseSoon"/> are the foods
/// of those lines that are due soon in the pantry, once each, soonest first, then by name; the food a substitute would use is not
/// one of them. A to-buy line with no substitute names at most two similar foods on hand in <see cref="RecipeLineFit.Similar"/> and stays to buy. Amounts are not compared. A pantry with nothing on hand is not <paramref name="Stocked"/> and says nothing.
/// </summary>
public sealed record RecipePantryFit(
    bool Stocked,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Substituted,
    int Unrecognised,
    IReadOnlyList<RecipeLineFit> Lines,
    IReadOnlyList<FoodDueSoon> UseSoon
)
{
    private const int SimilarNamed = 2;

    public static readonly RecipePantryFit NotStocked = new(false, [], [], 0, [], []);

    /// <summary>The fit of a recipe's lines, ignoring the lines with no text.</summary>
    public static RecipePantryFit Of(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock,
        Substitutes substitutes,
        SimilarFoods similar,
        IReadOnlyDictionary<string, DateOnly> dueSoon
    )
    {
        var read = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Text))
            .Select(l =>
            {
                var food = catalogue.Match(l.Text, l.Food);
                var fit = PantryRules.LineFitOf(food, onHand, outOfStock);
                var substitute =
                    fit == LineFit.ToBuy
                        ? substitutes.For(food!.Id, catalogue, onHand, outOfStock)
                        : null;
                IReadOnlyList<string> alike =
                    fit == LineFit.ToBuy && substitute is null
                        ?
                        [
                            .. similar
                                .For(food!.Id)
                                .Where(onHand.Contains)
                                .Select(catalogue.Find)
                                .OfType<Food>()
                                .Select(f => f.Name)
                                .Take(SimilarNamed),
                        ]
                        : [];
                return (
                    l.LineId,
                    Food: food,
                    Fit: substitute is null ? fit : LineFit.Substitute,
                    Substitute: substitute,
                    Similar: alike
                );
            })
            .ToList();
        var fit = PantryFit.Of(
            [
                .. read.Where(l => l.Food is not null && l.Fit != LineFit.Substitute)
                    .Select(l => new LineFood(l.LineId, l.Food!)),
            ],
            read.Count(l => l.Food is null),
            onHand,
            outOfStock
        );
        return new RecipePantryFit(
            true,
            fit.ToBuy,
            [.. read.Where(l => l.Fit == LineFit.Substitute).Select(l => l.Food!.Name).Distinct()],
            fit.Unrecognised,
            [.. read.Select(l => new RecipeLineFit(l.LineId, l.Fit, l.Substitute?.How, l.Similar))],
            [
                .. read.Where(l => l.Food is not null && dueSoon.ContainsKey(l.Food.Id))
                    .Select(l => l.Food!)
                    .DistinctBy(f => f.Id)
                    .Select(f => new FoodDueSoon(f.Name, dueSoon[f.Id]))
                    .OrderBy(f => f.UseBy)
                    .ThenBy(f => f.Name, StringComparer.Ordinal),
            ]
        );
    }
}
