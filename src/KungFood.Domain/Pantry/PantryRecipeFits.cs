using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What each recipe with ingredient lines needs from the store. <paramref name="Stocked"/> is whether the pantry has any food on
/// hand; when it has none, no recipe is listed.
/// </summary>
public sealed record PantryRecipeFits(bool Stocked, IReadOnlyList<RecipeShortfall> Recipes)
{
    public static readonly PantryRecipeFits NotStocked = new(false, []);

    public static PantryRecipeFits AssessRecipes(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock,
        Substitutes substitutes,
        IReadOnlyDictionary<string, DateOnly> dueSoon,
        IReadOnlySet<string>? ownOnHand = null
    ) =>
        new(
            true,
            [
                .. lines
                    .Where(l => !string.IsNullOrWhiteSpace(l.Text))
                    .GroupBy(l => l.RecipeId)
                    .Select(g =>
                    {
                        var fit = RecipePantryFit.AssessRecipe(
                            g,
                            catalogue,
                            onHand,
                            outOfStock,
                            substitutes,
                            SimilarFoods.None,
                            dueSoon,
                            ownOnHand
                        );
                        return new RecipeShortfall(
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
