using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

/// <summary>Asks the store what <see cref="SubRecipes"/> needs to judge the links of a recipe the household is saving.</summary>
internal static class SubRecipeLinks
{
    /// <summary>The recipe with its linked recipes' titles, or a <see cref="RecipeInvalid"/> at the first line whose link is refused. <paramref name="isNew"/>: it cannot be in a loop yet.</summary>
    public static async Task<Result<Recipe>> CheckAsync(
        Guid householdId,
        Recipe recipe,
        bool isNew,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var used = SubRecipes.Used(recipe);
        if (used.Count == 0)
            return Result.Ok(recipe);

        var titles = await recipes.ListTitlesAsync(householdId, used, cancellationToken);
        var known = titles.Keys.ToHashSet();
        IReadOnlyList<SubRecipeLink> links = isNew
            ? []
            : await recipes.ListSubRecipeLinksAsync(householdId, cancellationToken);
        for (var g = 0; g < recipe.IngredientGroups.Count; g++)
        for (var l = 0; l < recipe.IngredientGroups[g].Lines.Count; l++)
            if (
                recipe.IngredientGroups[g].Lines[l].SubRecipeId is { } id
                && SubRecipes.Refusal(recipe.Id, id, known, links) is { } reason
            )
                return Result.Fail<Recipe>(
                    new RecipeInvalid($"ingredientGroups[{g}].lines[{l}].subRecipeId", reason)
                );
        return Result.Ok(SubRecipes.WithTitles(recipe, titles));
    }

    /// <summary>The recipe as it is to be restored: the links that no longer hold are dropped, and the others carry their titles.</summary>
    public static async Task<Recipe> RestoredAsync(
        Guid householdId,
        Recipe recipe,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var used = SubRecipes.Used(recipe);
        if (used.Count == 0)
            return recipe;

        var titles = await recipes.ListTitlesAsync(householdId, used, cancellationToken);
        var links = await recipes.ListSubRecipeLinksAsync(householdId, cancellationToken);
        return SubRecipes.WithTitles(
            SubRecipes.WithoutRefusedLinks(recipe, titles.Keys.ToHashSet(), links),
            titles
        );
    }
}
