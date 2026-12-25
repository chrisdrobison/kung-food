using System.Text;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.Cookbooks;
using KungFood.Interactors.Export;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.PublicCookbooks;

[WolverineHandler]
public static class PublicCookbooksHandlers
{
    public static async Task<Result<PublicCookbookLink?>> Handle(
        GetPublicCookbookLink query,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.FindAsync(query.Caller.HouseholdId, query.CookbookId, cancellationToken)
            is null
            ? Result.Fail<PublicCookbookLink?>(new NoSuchCookbook())
            : Result.Ok(
                await links.FindAsync(query.Caller.HouseholdId, query.CookbookId, cancellationToken)
            );

    public static async Task<Result<PublicCookbookLink>> Handle(
        TurnOnPublicCookbookLink command,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.FindAsync(command.Caller.HouseholdId, command.CookbookId, cancellationToken)
            is null
            ? Result.Fail<PublicCookbookLink>(new NoSuchCookbook())
            : Result.Ok(
                await links.TurnOnAsync(
                    command.Caller.HouseholdId,
                    command.CookbookId,
                    command.Caller.AccountId,
                    PublicCookbookRules.GenerateToken(),
                    clock.GetUtcNow(),
                    cancellationToken
                )
            );

    public static async Task<Result> Handle(
        TurnOffPublicCookbookLink command,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        CancellationToken cancellationToken
    )
    {
        if (
            await cookbooks.FindAsync(
                command.Caller.HouseholdId,
                command.CookbookId,
                cancellationToken
            )
            is null
        )
            return Result.Fail(new NoSuchCookbook());

        await links.TurnOffAsync(command.Caller.HouseholdId, command.CookbookId, cancellationToken);
        return Result.Ok();
    }

    public static async Task<Result<PublicCookbookPage>> Handle(
        ReadPublicCookbook query,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var open = await FindPublicCookbookAsync(query.Token, cookbooks, links, cancellationToken);
        if (open.IsFailed)
            return open.ToResult<PublicCookbookPage>();

        var (householdId, cookbook) = open.Value;
        var listed = await CookbookRecipes.ListAsync(
            householdId,
            cookbook,
            recipes,
            photos,
            cancellationToken
        );
        var shown = listed.Select(r => r.Id).ToHashSet();
        var cover = CookbookCovers.PickCover(
            cookbook.CoverRecipeId,
            [.. listed.Select(r => r.Id)],
            listed.Where(r => KeepIfReady(r.Photo) is not null).Select(r => r.Id).ToHashSet()
        );
        return Result.Ok(
            new PublicCookbookPage(
                cookbook.Name,
                cookbook.Description,
                [
                    .. listed.Select(r =>
                        SharedRecipe.HideListingPrivateParts(
                            r with
                            {
                                Photo = KeepIfReady(r.Photo),
                            }
                        )
                    ),
                ],
                [
                    .. cookbook
                        .Sections.Select(x => new PublicCookbookSection(
                            x.Name,
                            [.. x.RecipeIds.Where(shown.Contains)]
                        ))
                        .Where(x => x.RecipeIds.Count > 0),
                ],
                cookbook.Colour,
                cover?.RecipeId
            )
        );
    }

    public static async Task<Result<PublicRecipePage>> Handle(
        ReadPublicRecipe query,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var open = await FindPublicCookbookAsync(
            query.Token,
            cookbooks,
            links,
            cancellationToken,
            query.RecipeId
        );
        if (open.IsFailed)
            return open.ToResult<PublicRecipePage>();

        var (householdId, cookbook) = open.Value;
        if (
            await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is not { } found
        )
            return Result.Fail<PublicRecipePage>(new NoSuchPublicPage());

        var recipe = SharedRecipe.HidePrivateParts(
            found with
            {
                Photo = KeepIfReady(
                    await photos.FindAsync(householdId, found.Id, cancellationToken)
                ),
            }
        );
        var image = PublicCookbookRules.FindPreviewVariant(recipe.Photo);
        var jsonLd = RecipeJsonLd.Write(
            recipe,
            image is null
                ? null
                : query.Origin
                    + PublicCookbookRules.BuildPhotoPath(
                        query.Token!,
                        recipe.Id,
                        recipe.Photo!,
                        image
                    ),
            withKungFoodExtension: false
        );
        return Result.Ok(
            new PublicRecipePage(cookbook.Name, recipe, Encoding.UTF8.GetString(jsonLd))
        );
    }

    public static async Task<Result<Blob>> Handle(
        ReadPublicRecipePhotoImage query,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        IRecipePhotoRepository photos,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var open = await FindPublicCookbookAsync(
            query.Token,
            cookbooks,
            links,
            cancellationToken,
            query.RecipeId
        );
        if (open.IsFailed)
            return open.ToResult<Blob>();

        var read = await RecipePhotoImages.ReadAsync(
            open.Value.HouseholdId,
            query.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
        return read.IsSuccess ? read : Result.Fail<Blob>(new NoSuchPublicPage());
    }

    /// <summary>Finds the cookbook a public token links to; every miss is the same refusal.</summary>
    private static async Task<
        Result<(Guid HouseholdId, Domain.Cookbooks.Cookbook Cookbook)>
    > FindPublicCookbookAsync(
        string? token,
        ICookbookRepository cookbooks,
        IPublicCookbookLinkRepository links,
        CancellationToken cancellationToken,
        Guid? recipeId = null
    )
    {
        if (
            !PublicCookbookRules.IsToken(token)
            || await links.FindByTokenAsync(token!, cancellationToken) is not { } access
            || await cookbooks.FindAsync(access.HouseholdId, access.CookbookId, cancellationToken)
                is not { } cookbook
            || (recipeId is { } id && !cookbook.RecipeIds.Contains(id))
        )
            return Result.Fail<(Guid, Domain.Cookbooks.Cookbook)>(new NoSuchPublicPage());

        return Result.Ok((access.HouseholdId, cookbook));
    }

    private static RecipePhoto? KeepIfReady(RecipePhoto? photo) =>
        photo is { State: RecipePhotoState.Ready } ? photo : null;
}
