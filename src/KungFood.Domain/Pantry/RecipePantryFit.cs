using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>What the pantry says of one recipe. Amounts are not compared.</summary>
/// <param name="Stocked">Whether the pantry has anything on hand; when not, the rest is empty.</param>
/// <param name="Missing">The names of the foods to buy, once each, in recipe order.</param>
/// <param name="Substituted">The names of the foods something on hand can stand in for, once each, in recipe order.</param>
/// <param name="Unrecognised">How many lines the catalogue does not know and no own item covers.</param>
/// <param name="Lines">The fits of the lines with text.</param>
/// <param name="UseSoon">The recipe's foods due soon in the pantry, soonest first, without those only a substitute would use.</param>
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
    public static RecipePantryFit AssessRecipe(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock,
        Substitutes substitutes,
        SimilarFoods similar,
        IReadOnlyDictionary<string, DateOnly> dueSoon,
        IReadOnlySet<string>? ownOnHand = null,
        IReadOnlySet<string>? low = null
    )
    {
        var read = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Text))
            .Select(l =>
            {
                var food = catalogue.Match(l.Text, l.Food);
                var fit = PantryRules.JudgeLineFit(
                    food,
                    onHand,
                    outOfStock,
                    food is null
                        && ownOnHand is not null
                        && PantryRules.IsCoveredByOwnItem(l.Text, l.Food, ownOnHand)
                );
                var substitute =
                    fit == LineFit.ToBuy
                        ? substitutes.FindSubstitute(food!.Id, catalogue, onHand, outOfStock)
                        : null;
                IReadOnlyList<string> alike =
                    fit == LineFit.ToBuy && substitute is null
                        ?
                        [
                            .. similar
                                .FindSimilar(food!.Id)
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
        var fit = PantryFit.Assess(
            [
                .. read.Where(l => l.Food is not null && l.Fit != LineFit.Substitute)
                    .Select(l => new LineFood(l.LineId, l.Food!)),
            ],
            read.Count(l => l.Fit == LineFit.Unrecognised),
            onHand,
            outOfStock
        );
        return new RecipePantryFit(
            true,
            fit.ToBuy,
            [.. read.Where(l => l.Fit == LineFit.Substitute).Select(l => l.Food!.Name).Distinct()],
            fit.Unrecognised,
            [
                .. read.Select(l => new RecipeLineFit(
                    l.LineId,
                    l.Fit,
                    l.Substitute?.How,
                    l.Similar,
                    l.Fit == LineFit.OnHand
                        && l.Food is not null
                        && low?.Contains(l.Food.Id) == true
                )),
            ],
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
