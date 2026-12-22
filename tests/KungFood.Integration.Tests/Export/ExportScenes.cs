using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Export;

/// <summary>Export and archive steps the tests share, through the bus.</summary>
internal static class ExportScenes
{
    public static readonly DateTimeOffset Today = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    public static async Task<Recipe> Make(this UseCaseSystem app, Caller who, string title) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("1/3 cup oil", 1, 3, "cup", "oil", null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new("Heat.")])]
                )
            )
        ).Value;

    public static async Task<Recipe> Retitle(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        string title
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new UpdateRecipe(who, recipe.Id, recipe.Version, title, [], [])
            )
        ).Value;

    /// <summary>Stores a recipe with the ids and times it carries.</summary>
    public static Task<bool> Keep(this UseCaseSystem app, Caller who, Recipe recipe) =>
        app.UsePortAsync<IRecipeRepository, bool>(async recipes =>
        {
            await recipes.AddAsync(who.HouseholdId, recipe, who.AccountId);
            return true;
        });

    /// <summary>Adds a photo to a recipe and waits for its sizes.</summary>
    public static async Task<RecipePhoto> Photograph(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        byte[]? picture = null
    )
    {
        var photos = new PhotoWorld(app, who, recipe);
        await photos.AddAsync(picture ?? GeneratedPictures.CreatePng(400, 300));
        return await photos.WaitUntilSettledAsync(who);
    }

    public static string GetFileStem(Recipe recipe) =>
        $"{string.Join('-', recipe.Title.ToLowerInvariant().Split([' ', '(', ')'], StringSplitOptions.RemoveEmptyEntries))}-{recipe.Id.ToString("N")[..8]}";

    public static async Task<ReadArchive> Download(this UseCaseSystem app, Caller who)
    {
        ReadArchive? read = null;
        await app.Send<Result>(
            new ExportHousehold(who, async (archive, _) =>
                read = await ReadArchive.ReadAsync(archive)
            )
        );
        return read!;
    }

    public static async Task<ExportedRecipeFile> Download(
        this UseCaseSystem app,
        Caller who,
        Guid recipeId
    ) => (await app.Send<Result<ExportedRecipeFile>>(new ExportRecipe(who, recipeId))).Value;
}
