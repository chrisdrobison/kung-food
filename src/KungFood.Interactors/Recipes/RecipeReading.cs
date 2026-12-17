using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Interactors.Recipes;

internal static class RecipeReading
{
    /// <summary>The recipe with the catalogue's foods on its lines and the foods that an eater of the roster does not eat marked.</summary>
    public static Recipe Marked(
        Recipe recipe,
        FoodCatalogue catalogue,
        IReadOnlyList<Eater> roster
    ) =>
        recipe.WithKnownFoods(catalogue) with
        {
            FoodConflicts = FoodConflicts.For(recipe.MatchedLines(catalogue), roster),
            HouseholdAvoidsFoods = roster.Any(e => e.FoodExclusions.Count > 0),
        };
}
