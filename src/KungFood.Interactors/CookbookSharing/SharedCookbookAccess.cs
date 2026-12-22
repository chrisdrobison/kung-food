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
    /// <summary>Finds a shared cookbook and the caller's role; without a share it is not found.</summary>
    public static async Task<
        Result<(Guid OwnerHouseholdId, Cookbook Cookbook, CookbookShareRole Role)>
    > FindSharedCookbookAsync(
        Caller caller,
        Guid cookbookId,
        Guid? recipeId,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    )
    {
        if (
            await shares.FindAccessAsync(caller.HouseholdId, cookbookId, cancellationToken)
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
