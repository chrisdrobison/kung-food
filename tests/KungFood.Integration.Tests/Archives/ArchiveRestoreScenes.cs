using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Recipes;
using KungFood.Domain.Archives;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Archives;

/// <summary>Archive restore steps the tests share, through the bus.</summary>
internal static class ArchiveRestoreScenes
{
    public static Task<Result<ArchiveRestore>> StartRestoreAsync(
        this UseCaseSystem app,
        Caller who,
        byte[] zip,
        string? fileName = "kung-food-2026-12-07.zip"
    ) => app.Send<Result<ArchiveRestore>>(new StartArchiveRestore(who, fileName, zip));

    public static async Task<ArchiveRestore> WaitUntilSettledAsync(
        this UseCaseSystem app,
        Caller who,
        Guid restoreId
    )
    {
        ArchiveRestore? read = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                read = (
                    await app.Send<Result<ArchiveRestore>>(new GetArchiveRestore(who, restoreId))
                ).Value;
                return read.Status is ArchiveRestoreStatus.Done or ArchiveRestoreStatus.Failed;
            },
            "the archive to be brought in",
            60
        );
        return read!;
    }

    public static async Task<ArchiveRestore> BringInArchiveAsync(
        this UseCaseSystem app,
        Caller who,
        byte[] zip
    ) => await app.WaitUntilSettledAsync(who, (await app.StartRestoreAsync(who, zip)).Value.Id);

    public static async Task<IReadOnlyList<RecipeListing>> ListRecipesAsync(
        this UseCaseSystem app,
        Caller who
    ) =>
        (
            await app.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, null, null))
        ).Value;

    public static async Task<Recipe> Read(this UseCaseSystem app, Caller who, Guid recipeId) =>
        (await app.Send<Result<Recipe>>(new GetRecipe(who, recipeId))).Value;

    public static async Task WaitUntilPhotosSettledAsync(this UseCaseSystem app, Caller who)
    {
        foreach (var listing in await app.ListRecipesAsync(who))
            await Eventually.MustHoldAsync(
                async () =>
                    (await app.Read(who, listing.Id)).Photo
                        is not { State: RecipePhotoState.Processing },
                "the restored photo to stop processing",
                60
            );
    }
}
