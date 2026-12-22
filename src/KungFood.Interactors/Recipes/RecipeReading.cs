using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

internal static class RecipeReading
{
    /// <summary>The recipe with the catalogue's foods on its lines, weighed by the household's own weights where it has set one.</summary>
    public static async Task<Recipe> WithFoodsAsync(
        Recipe recipe,
        Guid householdId,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    ) =>
        recipe
            .WithKnownFoods(await foods.GetAsync(cancellationToken))
            .WithHouseholdWeights(await weights.ListAsync(householdId, cancellationToken));

    /// <summary>The recipe with the catalogue's foods on its lines, weighed by <paramref name="weights"/>, and those of <paramref name="foodsToCheck"/> that an eater of the roster does not eat marked.</summary>
    public static Recipe AnnotateFoods(
        Recipe recipe,
        FoodCatalogue catalogue,
        IReadOnlyList<Eater> roster,
        IReadOnlyList<HouseholdFoodWeight> weights,
        IReadOnlyList<LineFood> foodsToCheck
    ) =>
        recipe.WithKnownFoods(catalogue).WithHouseholdWeights(weights) with
        {
            FoodConflicts = FoodConflicts.FindConflicts(foodsToCheck, roster),
        };
}
