using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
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
            clock.GetUtcNow(),
            command.Role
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
                            share.Role,
                            reader.Name,
                            share.AcceptedAt,
                            null
                        )
                    );
            }
            else
                links.Add(
                    new CookbookShareListing(
                        share.Id,
                        share.CreatedAt,
                        share.Role,
                        null,
                        null,
                        share.ExpiresAt
                    )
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

    public static async Task<Result> Handle(
        SetCookbookShareRole command,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    ) =>
        await shares.SetRoleAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            command.ShareId,
            command.Role,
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
                accepted.OwnerHouseholdId,
                accepted.CookbookId,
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
            if (
                await ListingOfAsync(
                    access.OwnerHouseholdId,
                    access.CookbookId,
                    cookbooks,
                    households,
                    cancellationToken
                ) is
                { } one
            )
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
                access.Role,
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

        return Result.Ok(
            await ReadAsync(
                found,
                access.OwnerHouseholdId,
                query.Caller.HouseholdId,
                photos,
                foods,
                households,
                eaters,
                cancellationToken
            )
        );
    }

    public static async Task<Result<Recipe>> Handle(
        UpdateSharedRecipe command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var editable = await EditableAsync(
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (editable.IsFailed)
            return editable.ToResult<Recipe>();

        var ownerId = editable.Value.OwnerHouseholdId;
        var saved = await RecipeSaving.UpdateAsync(
            ownerId,
            command.Caller.AccountId,
            command.RecipeId,
            command.Version,
            new RecipeContent(
                command.Title,
                command.IngredientGroups,
                command.StepGroups,
                command.Facts
            ),
            keepTags: true,
            recipes,
            clock,
            cancellationToken
        );
        return saved.IsFailed
            ? saved
            : Result.Ok(
                await ReadAsync(
                    saved.Value,
                    ownerId,
                    command.Caller.HouseholdId,
                    photos,
                    foods,
                    households,
                    eaters,
                    cancellationToken
                )
            );
    }

    public static async Task<Result> Handle(
        TakeRecipeOutOfSharedCookbook command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var editable = await EditableAsync(
            command.Caller,
            command.CookbookId,
            null,
            cookbooks,
            shares,
            cancellationToken
        );
        if (editable.IsFailed)
            return editable.ToResult();
        if (!editable.Value.Cookbook.RecipeIds.Contains(command.RecipeId))
            return Result.Ok();

        await cookbooks.RemoveRecipeAsync(
            editable.Value.OwnerHouseholdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        SetSharedCookbookOrder command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var editable = await EditableAsync(
            command.Caller,
            command.CookbookId,
            null,
            cookbooks,
            shares,
            cancellationToken
        );
        if (editable.IsFailed)
            return editable.ToResult();
        if (!CookbookRules.IsReorderingOf(command.RecipeIds, editable.Value.Cookbook.RecipeIds))
            return Result.Fail(new CookbookOrderMismatch());

        await cookbooks.SetOrderAsync(
            editable.Value.OwnerHouseholdId,
            command.CookbookId,
            command.RecipeIds,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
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

    // The share is found by the caller's household, then the cookbook, then the recipe in it, and only then the role,
    // so a household that has no right to know is told nothing more than "not found".
    private static async Task<Result<(Guid OwnerHouseholdId, Cookbook Cookbook)>> EditableAsync(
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
            return Result.Fail<(Guid, Cookbook)>(new NoSuchCookbook());
        if (recipeId is { } id && !cookbook.RecipeIds.Contains(id))
            return Result.Fail<(Guid, Cookbook)>(new NoSuchRecipe());
        return access.Role == CookbookShareRole.Editor
            ? Result.Ok((access.OwnerHouseholdId, cookbook))
            : Result.Fail<(Guid, Cookbook)>(new CookbookReadOnly());
    }

    private static async Task<Recipe> ReadAsync(
        Recipe recipe,
        Guid ownerHouseholdId,
        Guid readerHouseholdId,
        IRecipePhotoRepository photos,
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
        return SharedRecipe.Of(
            RecipeReading.Marked(recipe, await foods.GetAsync(cancellationToken), roster) with
            {
                Photo = await photos.FindAsync(ownerHouseholdId, recipe.Id, cancellationToken),
            }
        );
    }

    private static async Task<SharedCookbookListing?> ListingOfAsync(
        Guid ownerHouseholdId,
        Guid cookbookId,
        ICookbookRepository cookbooks,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.FindAsync(ownerHouseholdId, cookbookId, cancellationToken) is { } cookbook
        && await households.FindAsync(ownerHouseholdId, cancellationToken) is { } owner
            ? new SharedCookbookListing(
                cookbook.Id,
                cookbook.Name,
                cookbook.Description,
                cookbook.RecipeIds.Count,
                owner.Name
            )
            : null;
}
