using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.RecipePhotos;

/// <summary>A household with one recipe and the photo steps on it.</summary>
internal sealed record PhotoWorld(UseCaseSystem App, Caller Sam, Recipe Recipe)
{
    public static async Task<PhotoWorld> StartAsync(UseCaseSystem app)
    {
        var sam = await app.CreateHouseholdAsync();
        var recipe = (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Omelette",
                    [
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("2 eggs", 2, 1, null, "eggs", null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new("Whisk.")])]
                )
            )
        ).Value;
        return new PhotoWorld(app, sam, recipe);
    }

    public int Blobs => App.Blobs.CountHeldBlobs(Sam.HouseholdId);

    public Task<Result<RecipePhoto>> AddAsync(
        byte[] picture,
        Caller? caller = null,
        Guid? recipeId = null
    ) =>
        App.Send<Result<RecipePhoto>>(
            new AddRecipePhoto(caller ?? Sam, recipeId ?? Recipe.Id, picture)
        );

    public Task<Result> RemoveAsync(Caller? caller = null, Guid? recipeId = null) =>
        App.Send<Result>(new RemoveRecipePhoto(caller ?? Sam, recipeId ?? Recipe.Id));

    public async Task<Recipe> ReadAsync(Caller? caller = null) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(caller ?? Sam, Recipe.Id))).Value;

    public Task<Result<Blob>> ReadImageAsync(
        string variant,
        Caller? caller = null,
        Guid? recipeId = null
    ) =>
        App.Send<Result<Blob>>(
            new GetRecipePhotoImage(caller ?? Sam, recipeId ?? Recipe.Id, variant)
        );

    /// <summary>Waits for the photo's background work and returns the photo.</summary>
    public async Task<RecipePhoto> WaitUntilSettledAsync(Caller? caller = null)
    {
        RecipePhoto? photo = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                photo = (await ReadAsync(caller)).Photo;
                return photo is { State: not RecipePhotoState.Processing };
            },
            "the recipe's photo to stop processing"
        );
        return photo!;
    }

    public Task<bool> WaitForBlobCountAsync(int expected) =>
        Eventually.Is(() => Task.FromResult(Blobs == expected));
}
