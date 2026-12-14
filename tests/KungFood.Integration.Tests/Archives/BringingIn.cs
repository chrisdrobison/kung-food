using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Recipes;
using KungFood.Domain.Archives;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Archives;

// What the archive tests do over and over: bring an upload in through the bus and wait for the work to end.
internal static class BringingIn
{
    public static Task<Result<ArchiveRestore>> Start(
        this UseCaseSystem app,
        Caller who,
        byte[] zip,
        string? fileName = "kung-food-2026-12-07.zip"
    ) => app.Send<Result<ArchiveRestore>>(new StartArchiveRestore(who, fileName, zip));

    public static async Task<ArchiveRestore> Settled(
        this UseCaseSystem app,
        Caller who,
        Guid restoreId
    )
    {
        ArchiveRestore? read = null;
        await Eventually.Must(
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

    public static async Task<ArchiveRestore> Run(this UseCaseSystem app, Caller who, byte[] zip) =>
        await app.Settled(who, (await app.Start(who, zip)).Value.Id);

    public static async Task<IReadOnlyList<RecipeListing>> RecipesOf(
        this UseCaseSystem app,
        Caller who
    ) =>
        (
            await app.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, null, null))
        ).Value;

    public static async Task<Recipe> Read(this UseCaseSystem app, Caller who, Guid recipeId) =>
        (await app.Send<Result<Recipe>>(new GetRecipe(who, recipeId))).Value;

    public static async Task PhotosSettled(this UseCaseSystem app, Caller who)
    {
        foreach (var listing in await app.RecipesOf(who))
            await Eventually.Must(
                async () =>
                    (await app.Read(who, listing.Id)).Photo
                        is not { State: RecipePhotoState.Processing },
                "the restored photo to stop processing",
                60
            );
    }
}
