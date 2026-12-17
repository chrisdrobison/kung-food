using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Cookbooks;
using KungFood.Interactors.Eaters;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.CookbookSharing;

[WolverineHandler]
public static class CookbookSharingHandlers
{
    public static async Task<Result<IssuedCookbookShare>> Handle(
        CreateCookbookShare command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken) is null)
            return Result.Fail<IssuedCookbookShare>(new NoSuchCookbook());

        var issued = CookbookShareRules.Issue(
            Guid.CreateVersion7(),
            command.CookbookId,
            command.Caller.AccountId,
            clock.GetUtcNow()
        );
        await shares.AddAsync(
            householdId,
            issued.Share,
            CookbookShareRules.HashOf(issued.Token)!,
            cancellationToken
        );
        return Result.Ok(issued);
    }

    public static async Task<Result<IReadOnlyList<CookbookShareListing>>> Handle(
        ListCookbookShares query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<CookbookShareListing>>(new NoSuchCookbook());

        var listed = new List<CookbookShareListing>();
        var links = new List<CookbookShareListing>();
        foreach (
            var share in await shares.ListAsync(
                householdId,
                query.CookbookId,
                clock.GetUtcNow(),
                cancellationToken
            )
        )
            if (share.SharedWithHouseholdId is { } readerId)
            {
                if (await households.FindAsync(readerId, cancellationToken) is { } reader)
                    listed.Add(
                        new CookbookShareListing(
                            share.Id,
                            share.CreatedAt,
                            reader.Name,
                            share.AcceptedAt,
                            null
                        )
                    );
            }
            else
                links.Add(
                    new CookbookShareListing(share.Id, share.CreatedAt, null, null, share.ExpiresAt)
                );

        return Result.Ok<IReadOnlyList<CookbookShareListing>>([
            .. listed
                .OrderBy(s => s.HouseholdName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(s => s.CreatedAt)
                .ThenBy(s => s.Id),
            .. links,
        ]);
    }

    public static async Task<Result> Handle(
        EndCookbookShare command,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    ) =>
        await shares.EndAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            command.ShareId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbookShare());

    public static async Task<Result<SharedCookbookListing>> Handle(
        AcceptCookbookShare command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (CookbookShareRules.HashOf(command.Token) is not { } hash)
            return Result.Fail<SharedCookbookListing>(new CookbookShareNotUsable());

        var accepted = await shares.AcceptAsync(
            command.Caller.HouseholdId,
            command.Caller.AccountId,
            hash,
            clock.GetUtcNow(),
            cancellationToken
        );
        if (accepted is null)
            return Result.Fail<SharedCookbookListing>(new CookbookShareNotUsable());
        if (accepted.Outcome == CookbookShareOutcome.YourOwn)
            return Result.Fail<SharedCookbookListing>(new CookbookAlreadyYours());

        return
            await ListingOfAsync(
                new CookbookShareAccess(accepted.OwnerHouseholdId, accepted.CookbookId),
                cookbooks,
                households,
                cancellationToken
            )
                is { } listing
            ? Result.Ok(listing)
            : Result.Fail<SharedCookbookListing>(new CookbookShareNotUsable());
    }

    public static async Task<IReadOnlyList<SharedCookbookListing>> Handle(
        ListSharedCookbooks query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var listed = new List<SharedCookbookListing>();
        foreach (
            var access in await shares.ListReadAsync(query.Caller.HouseholdId, cancellationToken)
        )
            if (await ListingOfAsync(access, cookbooks, households, cancellationToken) is { } one)
                listed.Add(one);

        return
        [
            .. listed
                .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.Id),
        ];
    }

    public static async Task<Result<SharedCookbookContents>> Handle(
        GetSharedCookbook query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        if (
            await shares.FindAsync(query.Caller.HouseholdId, query.CookbookId, cancellationToken)
                is not { } access
            || await cookbooks.FindAsync(
                access.OwnerHouseholdId,
                access.CookbookId,
                cancellationToken
            )
                is not { } cookbook
            || await households.FindAsync(access.OwnerHouseholdId, cancellationToken)
                is not { } owner
        )
            return Result.Fail<SharedCookbookContents>(new NoSuchCookbook());

        var listed = await CookbookRecipes.ListAsync(
            access.OwnerHouseholdId,
            cookbook,
            recipes,
            photos,
            cancellationToken
        );
        return Result.Ok(
            new SharedCookbookContents(
                cookbook.Id,
                cookbook.Name,
                cookbook.Description,
                owner.Name,
                [.. listed.Select(SharedRecipe.Listed)]
            )
        );
    }

    public static async Task<Result> Handle(
        LeaveSharedCookbook command,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    ) =>
        await shares.LeaveAsync(command.Caller.HouseholdId, command.CookbookId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbook());

    public static async Task<Result<Recipe>> Handle(
        GetSharedRecipe query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var access = await shares.FindAsync(
            query.Caller.HouseholdId,
            query.CookbookId,
            cancellationToken
        );
        if (
            access is null
            || await cookbooks.FindAsync(
                access.OwnerHouseholdId,
                access.CookbookId,
                cancellationToken
            )
                is not { } cookbook
        )
            return Result.Fail<Recipe>(new NoSuchCookbook());
        if (
            !cookbook.RecipeIds.Contains(query.RecipeId)
            || await recipes.FindAsync(access.OwnerHouseholdId, query.RecipeId, cancellationToken)
                is not { } found
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());

        var roster = await EaterRoster.ReadAsync(
            query.Caller.HouseholdId,
            households,
            eaters,
            cancellationToken
        );
        return Result.Ok(
            SharedRecipe.Of(
                RecipeReading.Marked(found, await foods.GetAsync(cancellationToken), roster) with
                {
                    Photo = await photos.FindAsync(
                        access.OwnerHouseholdId,
                        query.RecipeId,
                        cancellationToken
                    ),
                }
            )
        );
    }

    public static async Task<Result<Blob>> Handle(
        GetSharedRecipePhotoImage query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipePhotoRepository photos,
        IBlobStore blobs,
        CancellationToken cancellationToken
    )
    {
        var access = await shares.FindAsync(
            query.Caller.HouseholdId,
            query.CookbookId,
            cancellationToken
        );
        if (
            access is null
            || await cookbooks.FindAsync(
                access.OwnerHouseholdId,
                access.CookbookId,
                cancellationToken
            )
                is not { } cookbook
        )
            return Result.Fail<Blob>(new NoSuchCookbook());
        if (!cookbook.RecipeIds.Contains(query.RecipeId))
            return Result.Fail<Blob>(new NoSuchRecipe());

        return await RecipePhotoImages.ReadAsync(
            access.OwnerHouseholdId,
            query.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
    }

    private static async Task<SharedCookbookListing?> ListingOfAsync(
        CookbookShareAccess access,
        ICookbookRepository cookbooks,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.FindAsync(access.OwnerHouseholdId, access.CookbookId, cancellationToken)
            is { } cookbook
        && await households.FindAsync(access.OwnerHouseholdId, cancellationToken) is { } owner
            ? new SharedCookbookListing(
                cookbook.Id,
                cookbook.Name,
                cookbook.Description,
                cookbook.RecipeIds.Count,
                owner.Name
            )
            : null;
}
