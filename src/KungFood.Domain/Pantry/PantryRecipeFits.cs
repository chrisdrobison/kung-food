using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What each recipe with ingredient lines needs from the store. <paramref name="Stocked"/> is whether the pantry has any food on
/// hand; when it has none, no recipe is listed.
/// </summary>
public sealed record PantryRecipeFits(bool Stocked, IReadOnlyList<PantryRecipeFit> Recipes)
{
    public static readonly PantryRecipeFits NotStocked = new(false, []);

    public static PantryRecipeFits Of(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock,
        Substitutes substitutes,
        IReadOnlyDictionary<string, DateOnly> dueSoon
    ) =>
        new(
            true,
            [
                .. lines
                    .Where(l => !string.IsNullOrWhiteSpace(l.Text))
                    .GroupBy(l => l.RecipeId)
                    .Select(g =>
                    {
                        var fit = RecipePantryFit.Of(
                            g,
                            catalogue,
                            onHand,
                            outOfStock,
                            substitutes,
                            SimilarFoods.None,
                            dueSoon
                        );
                        return new PantryRecipeFit(
                            g.Key,
                            fit.Missing,
                            fit.Substituted,
                            fit.Unrecognised,
                            fit.UseSoon
                        );
                    }),
            ]
        );
}
