using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Cookbooks;
using KungFood.Interactors.Eaters;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;
using Wolverine;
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
        var readable = await InCookbookAsync(
            query.Caller,
            query.CookbookId,
            query.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult<Recipe>();
        if (
            await recipes.FindAsync(
                readable.Value.OwnerHouseholdId,
                query.RecipeId,
                cancellationToken
            )
            is not { } found
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());

        return Result.Ok(
            await ReadAsync(
                found,
                readable.Value.OwnerHouseholdId,
                query.Caller.HouseholdId,
                photos,
                foods,
                households,
                eaters,
                cancellationToken
            )
        );
    }

    public static async Task<(Result<Recipe>, OutgoingMessages)> Handle(
        SaveCopyOfSharedRecipe command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var readable = await InCookbookAsync(
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return (readable.ToResult<Recipe>(), []);

        var ownerId = readable.Value.OwnerHouseholdId;
        if (
            await recipes.FindAsync(ownerId, command.RecipeId, cancellationToken)
            is not { } original
        )
            return (Result.Fail<Recipe>(new NoSuchRecipe()), []);
        if (await households.FindAsync(ownerId, cancellationToken) is not { } owner)
            return (Result.Fail<Recipe>(new NoSuchCookbook()), []);

        var householdId = command.Caller.HouseholdId;
        var now = clock.GetUtcNow();
        var copy = RecipeCopy.Of(
            original,
            Guid.CreateVersion7(),
            owner.Name,
            command.CookbookId,
            now
        );

        RecipePhoto? photo = null;
        BlobId? stored = null;
        if (
            await photos.FindAsync(ownerId, original.Id, cancellationToken)
                is { State: RecipePhotoState.Ready } source
            && source.Variants.Where(v => v.Format == PhotoVariantFormat.WebP).MaxBy(v => v.Edge)
                is { } variant
            && await blobs.ReadAsync(ownerId, variant.Blob, cancellationToken) is { } image
        )
        {
            stored = await blobs.StoreAsync(
                householdId,
                new Blob(image.Content, RecipePhotoRules.ContentTypeOf(ImageFormat.WebP)),
                cancellationToken
            );
            photo = new RecipePhoto(
                Guid.CreateVersion7(),
                copy.Id,
                stored.Value,
                ImageFormat.WebP,
                variant.Width,
                variant.Height,
                RecipePhotoState.Processing,
                command.Caller.AccountId,
                now
            );
        }

        try
        {
            await recipes.AddAsync(householdId, copy, command.Caller.AccountId, cancellationToken);
            if (photo is not null)
                await photos.ReplaceAsync(householdId, photo, cancellationToken);
        }
        catch
        {
            if (stored is { } kept)
                await blobs.RemoveAsync(householdId, kept, CancellationToken.None);
            throw;
        }

        var saved = copy.WithKnownFoods(await foods.GetAsync(cancellationToken)) with
        {
            Photo = photo,
        };
        return (
            Result.Ok(saved),
            photo is null ? [] : [new MakePhotoVariants(command.Caller, copy.Id, photo.Id)]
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
        var readable = await InCookbookAsync(
            query.Caller,
            query.CookbookId,
            query.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult<Blob>();

        return await RecipePhotoImages.ReadAsync(
            readable.Value.OwnerHouseholdId,
            query.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
    }

    // The share is found by the caller's household, then the cookbook, then the recipe in it, and the role only after,
    // so a household that has no right to know is told nothing more than "not found".
    private static async Task<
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

    private static async Task<Result<(Guid OwnerHouseholdId, Cookbook Cookbook)>> EditableAsync(
        Caller caller,
        Guid cookbookId,
        Guid? recipeId,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    )
    {
        var readable = await InCookbookAsync(
            caller,
            cookbookId,
            recipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult<(Guid, Cookbook)>();
        return readable.Value.Role == CookbookShareRole.Editor
            ? Result.Ok((readable.Value.OwnerHouseholdId, readable.Value.Cookbook))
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
