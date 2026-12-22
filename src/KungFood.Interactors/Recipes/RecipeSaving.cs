using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

internal static class RecipeSaving
{
    /// <summary>
    /// Saves a recipe of the household as its next version, by <paramref name="savedBy"/>, whose account may belong to another household.
    /// With <paramref name="keepTags"/> the tags in the content are ignored and the recipe keeps the ones it has.
    /// </summary>
    public static async Task<Result<Recipe>> UpdateAsync(
        Guid householdId,
        RecipeSavedBy savedBy,
        Guid recipeId,
        int? version,
        RecipeContent content,
        bool keepTags,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (await recipes.FindAsync(householdId, recipeId, cancellationToken) is not { } current)
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (version is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (version != current.Version)
            return Result.Fail<Recipe>(new RecipeVersionConflict());

        var built = RecipeBuilder.Build(
            current.Id,
            content.Title,
            content.IngredientGroups,
            content.StepGroups,
            RecipeIdentities.CreateForExisting(current),
            current.CreatedAt,
            clock.GetUtcNow(),
            current.Version + 1,
            keepTags
                ? (content.Facts ?? new RecipeFactsInput()) with
                {
                    Tags = current.Tags,
                }
                : content.Facts
        );
        if (built.IsFailed)
            return built;

        var checkedLinks = await SubRecipeLinkChecker.CheckAsync(
            householdId,
            built.Value,
            isNew: false,
            recipes,
            cancellationToken
        );
        if (checkedLinks.IsFailed)
            return checkedLinks;

        var updated = checkedLinks.Value with
        {
            Provenance = current.Provenance,
            CopiedFrom = current.CopiedFrom,
        };
        return await recipes.ReplaceAsync(
            householdId,
            updated,
            current.Version,
            savedBy,
            cancellationToken
        )
            ? Result.Ok(updated)
            : Result.Fail<Recipe>(new RecipeVersionConflict());
    }
}
