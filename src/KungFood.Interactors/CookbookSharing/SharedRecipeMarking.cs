using KungFood.Domain.CookbookActivity;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Interactors.CookbookActivity;
using KungFood.Interactors.Eaters;
using KungFood.Repositories;

namespace KungFood.Interactors.CookbookSharing;

internal static class SharedRecipeMarking
{
    /// <summary>Reads the marks of each listed recipe for the caller, in the same number of queries however many recipes there are.</summary>
    public static async Task<IReadOnlyDictionary<Guid, SharedRecipeMarks>> ReadMarksAsync(
        Caller caller,
        CookbookShareAccess access,
        IReadOnlyList<Guid> recipeIds,
        IRecipeRepository recipes,
        IRecipeCommentRepository comments,
        ICookbookActivityRepository activity,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var added = CookbookActivityRules.ListNewlyAddedRecipeIds(
            await CookbookActivityReading.ReadEntriesAsync(
                access.OwnerHouseholdId,
                access.CookbookId,
                caller,
                access.AcceptedAt,
                activity,
                cancellationToken
            )
        );
        var counts = await comments.CountByRecipeAsync(
            access.OwnerHouseholdId,
            access.CookbookId,
            cancellationToken
        );
        var conflicts = await FindOwnLineConflictsAsync(
            caller.HouseholdId,
            access.OwnerHouseholdId,
            recipeIds,
            recipes,
            foods,
            households,
            eaters,
            cancellationToken
        );
        var copies = await recipes.ListNewestCopyIdsAsync(
            caller.HouseholdId,
            recipeIds,
            cancellationToken
        );
        return recipeIds.ToDictionary(
            id => id,
            id => new SharedRecipeMarks(
                added.Contains(id),
                counts.GetValueOrDefault(id),
                conflicts.GetValueOrDefault(id) ?? [],
                copies.TryGetValue(id, out var copy) ? copy : null
            )
        );
    }

    /// <summary>
    /// The reader's eaters against each recipe's own lines, as the shared recipe shows them: the foods of a linked recipe would name
    /// what a recipe that is not shared holds. Reads no lines when no eater excludes a food.
    /// </summary>
    private static async Task<
        Dictionary<Guid, IReadOnlyList<RecipeFoodConflict>>
    > FindOwnLineConflictsAsync(
        Guid readerHouseholdId,
        Guid ownerHouseholdId,
        IReadOnlyList<Guid> recipeIds,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var roster = await EaterRoster.ReadAsync(
            readerHouseholdId,
            households,
            eaters,
            cancellationToken
        );
        if (roster.All(e => e.FoodExclusions.Count == 0))
            return [];

        var listed = recipeIds.ToHashSet();
        var lines = await recipes.ListIngredientLinesWithLinkedAsync(
            ownerHouseholdId,
            recipeIds,
            cancellationToken
        );
        return RecipeFoods
            .MatchLinesByRecipe(
                lines.Where(l => listed.Contains(l.RecipeId)),
                await foods.GetAsync(cancellationToken)
            )
            .ToDictionary(r => r.Key, r => FoodConflicts.FindConflicts(r.Value, roster));
    }
}
