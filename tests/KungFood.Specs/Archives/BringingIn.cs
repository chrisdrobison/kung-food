using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Cookbooks;
using KungFood.Application.Export;
using KungFood.Application.Recipes;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.Export;
using KungFood.Specs.Imports;
using KungFood.Specs.Recipes;
using KungFood.Testing;

namespace KungFood.Specs.Archives;

// What the archive specs do over and over: seed a household, take its archive, bring an upload in and wait for it to end.
internal static class BringingIn
{
    public static readonly byte[] PhotoBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5];

    public static async Task<(
        SpecSystem System,
        SignedUpAccount Sam,
        SignedUpAccount Lee
    )> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        system.Fake<FakeImageProcessor>().Facts = new ImageFacts(
            ImageFormat.Jpeg,
            4000,
            3000,
            ImageOrientation.TopLeft
        );
        return (
            system,
            await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"),
            await SignedUpAccount.RegisterAsync(system, "lee@example.com", "Lee")
        );
    }

    public static Task Keep(SpecSystem system, SignedUpAccount who, Recipe recipe) =>
        DownloadingARecipe.Keep(system, who, recipe);

    public static async Task Photograph(SpecSystem system, SignedUpAccount who, Recipe recipe)
    {
        var original = await system
            .Fake<InMemoryBlobStore>()
            .StoreAsync(who.Caller.HouseholdId, new Blob(PhotoBytes, "image/jpeg"));
        await system
            .Fake<InMemoryRecipePhotoRepository>()
            .ReplaceAsync(
                who.Caller.HouseholdId,
                new RecipePhoto(
                    Guid.NewGuid(),
                    recipe.Id,
                    original,
                    ImageFormat.Jpeg,
                    4000,
                    3000,
                    RecipePhotoState.Ready,
                    who.AccountId,
                    new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero)
                )
            );
    }

    public static async Task<Cookbook> Collect(
        SpecSystem system,
        SignedUpAccount who,
        string name,
        params Recipe[] recipes
    )
    {
        var book = (
            await system.Send<Result<Cookbook>>(new CreateCookbook(who.Caller, name, null))
        ).Value;
        foreach (var recipe in recipes)
            await system.Send<Result>(new AddRecipeToCookbook(who.Caller, book.Id, recipe.Id));
        return book;
    }

    public static async Task<Archived> Download(SpecSystem system, SignedUpAccount who)
    {
        Archived? read = null;
        await system.Send<Result>(
            new ExportHousehold(who.Caller, async (archive, _) =>
                read = await Archived.ReadAsync(archive)
            )
        );
        return read!;
    }

    public static async Task<Result<ArchiveRestore>> Start(
        SpecSystem system,
        SignedUpAccount who,
        byte[] zip,
        string? fileName = "kung-food-2026-12-07.zip"
    ) =>
        await system.Send<Result<ArchiveRestore>>(
            new StartArchiveRestore(who.Caller, fileName, zip)
        );

    public static async Task<ArchiveRestore> Settled(
        SpecSystem system,
        SignedUpAccount who,
        Guid restoreId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var read = (
                await system.Send<Result<ArchiveRestore>>(
                    new GetArchiveRestore(who.Caller, restoreId)
                )
            ).Value;
            if (
                read.Status is ArchiveRestoreStatus.Done or ArchiveRestoreStatus.Failed
                || DateTime.UtcNow > deadline
            )
                return read;
            await Task.Delay(20);
        }
    }

    public static async Task<ArchiveRestore> Run(SpecSystem system, SignedUpAccount who, byte[] zip)
    {
        var started = await Start(system, who, zip);
        return await Settled(system, who, started.Value.Id);
    }

    public static async Task<IReadOnlyList<RecipeListing>> RecipesOf(
        SpecSystem system,
        SignedUpAccount who
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(who.Caller, null, null)
            )
        ).Value;

    public static async Task PhotosSettled(SpecSystem system, SignedUpAccount who)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var processing = false;
            foreach (var listing in await RecipesOf(system, who))
                processing |=
                    await system
                        .Fake<InMemoryRecipePhotoRepository>()
                        .FindAsync(who.Caller.HouseholdId, listing.Id)
                        is { State: RecipePhotoState.Processing };
            if (!processing)
                return;
            await Task.Delay(20);
        }
    }
}
