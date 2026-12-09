using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Specs.Recipes;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.RecipePhotos;

// The system with in-memory recipes, photos and blobs and a scripted image processor, and a member who owns a recipe.
internal sealed record PhotosSystem(SpecSystem System, SignedUpAccount Sam, Recipe Recipe)
    : IAsyncDisposable
{
    public static readonly byte[] Bytes = [1, 2, 3, 4];

    public static async Task<PhotosSystem> StartAsync(
        Action<IServiceCollection>? replace = null,
        ImageFacts? facts = null
    )
    {
        var system = await ImportsSystem.StartAsync(replace: replace);
        system.Fake<FakeImageProcessor>().Facts = facts
            ?? new ImageFacts(ImageFormat.Jpeg, 4000, 3000, ImageOrientation.TopLeft);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var recipe = (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam.Caller,
                    "Omelette",
                    [
                        new IngredientGroupDraft(
                            null,
                            [new IngredientLineDraft("2 eggs", 2, 1, null, "eggs", null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Whisk.")])]
                )
            )
        ).Value;
        return new PhotosSystem(system, sam, recipe);
    }

    public FakeImageProcessor Images => System.Fake<FakeImageProcessor>();

    public InMemoryBlobStore Blobs => System.Fake<InMemoryBlobStore>();

    public Task<Result<RecipePhoto>> AddAsync(
        Caller? caller = null,
        Guid? recipeId = null,
        byte[]? content = null
    ) =>
        System.Send<Result<RecipePhoto>>(
            new AddRecipePhoto(caller ?? Sam.Caller, recipeId ?? Recipe.Id, content ?? Bytes)
        );

    public Task<Result> RemoveAsync(Caller? caller = null, Guid? recipeId = null) =>
        System.Send<Result>(new RemoveRecipePhoto(caller ?? Sam.Caller, recipeId ?? Recipe.Id));

    public async Task<Recipe> ReadAsync(Caller? caller = null) =>
        (await System.Send<Result<Recipe>>(new GetRecipe(caller ?? Sam.Caller, Recipe.Id))).Value;

    public Task<Result<global::KungFood.Domain.Blobs.Blob>> ImageAsync(
        string variant,
        Caller? caller = null,
        Guid? recipeId = null
    ) =>
        System.Send<Result<global::KungFood.Domain.Blobs.Blob>>(
            new GetRecipePhotoImage(caller ?? Sam.Caller, recipeId ?? Recipe.Id, variant)
        );

    // Waits for the background work on the recipe's photo to end and returns the photo as then read.
    public async Task<RecipePhoto> SettledAsync(Caller? caller = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var photo = (await ReadAsync(caller)).Photo;
            if (photo is { State: not RecipePhotoState.Processing } || DateTime.UtcNow > deadline)
                return photo!;
            await Task.Delay(20);
        }
    }

    public ValueTask DisposeAsync() => System.DisposeAsync();
}
