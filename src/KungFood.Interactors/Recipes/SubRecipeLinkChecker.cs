using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

/// <summary>Asks the store what <see cref="SubRecipes"/> needs to judge the links of a recipe the household is saving.</summary>
internal static class SubRecipeLinkChecker
{
    /// <summary>The recipe with its linked recipes' titles and yields, or a <see cref="RecipeInvalid"/> at the first line whose link is refused. <paramref name="isNew"/>: it cannot be in a loop yet.</summary>
    public static async Task<Result<Recipe>> CheckAsync(
        Guid householdId,
        Recipe recipe,
        bool isNew,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var used = SubRecipes.ListUsedRecipeIds(recipe);
        if (used.Count == 0)
            return Result.Ok(recipe);

        var linked = await recipes.ListTitlesAndYieldsAsync(householdId, used, cancellationToken);
        var known = linked.Keys.ToHashSet();
        IReadOnlyList<SubRecipeLink> links = isNew
            ? []
            : await recipes.ListSubRecipeLinksAsync(householdId, cancellationToken);
        for (var g = 0; g < recipe.IngredientGroups.Count; g++)
        for (var l = 0; l < recipe.IngredientGroups[g].Lines.Count; l++)
            if (
                recipe.IngredientGroups[g].Lines[l].SubRecipeId is { } id
                && SubRecipes.ExplainRefusal(recipe.Id, id, known, links) is { } reason
            )
                return Result.Fail<Recipe>(
                    new RecipeInvalid($"ingredientGroups[{g}].lines[{l}].subRecipeId", reason)
                );
        return Result.Ok(SubRecipes.WithLinked(recipe, linked));
    }

    /// <summary>The recipe as it is to be restored: the links that no longer hold are dropped, and the others carry their titles and yields.</summary>
    public static async Task<Recipe> DropBrokenLinksAsync(
        Guid householdId,
        Recipe recipe,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var used = SubRecipes.ListUsedRecipeIds(recipe);
        if (used.Count == 0)
            return recipe;

        var linked = await recipes.ListTitlesAndYieldsAsync(householdId, used, cancellationToken);
        var links = await recipes.ListSubRecipeLinksAsync(householdId, cancellationToken);
        return SubRecipes.WithLinked(
            SubRecipes.WithoutRefusedLinks(recipe, linked.Keys.ToHashSet(), links),
            linked
        );
    }
}
