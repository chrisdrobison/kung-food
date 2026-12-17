using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Interactors.CookbookSharing;

internal static class SharedCookbookAccess
{
    // The share is found by the caller's household, then the cookbook, then the recipe in it, and the role only after,
    // so a household that has no right to know is told nothing more than "not found".
    public static async Task<
        Result<(Guid OwnerHouseholdId, Cookbook Cookbook, CookbookShareRole Role)>
    > InCookbookAsync(
        Caller caller,
        Guid cookbookId,
        Guid? recipeId,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    )
    {
        if (
            await shares.FindAsync(caller.HouseholdId, cookbookId, cancellationToken)
                is not { } access
            || await cookbooks.FindAsync(
                access.OwnerHouseholdId,
                access.CookbookId,
                cancellationToken
            )
                is not { } cookbook
        )
            return Result.Fail<(Guid, Cookbook, CookbookShareRole)>(new NoSuchCookbook());
        if (recipeId is { } id && !cookbook.RecipeIds.Contains(id))
            return Result.Fail<(Guid, Cookbook, CookbookShareRole)>(new NoSuchRecipe());
        return Result.Ok((access.OwnerHouseholdId, cookbook, access.Role));
    }
}
