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

// What the export and archive tests do over and over, each through the bus.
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
                        new IngredientGroupDraft(
                            null,
                            [new IngredientLineDraft("1/3 cup oil", 1, 3, "cup", "oil", null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Heat.")])]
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

    // Keeps a recipe with the ids and times it carries, which the handlers would not give it.
    public static Task<bool> Keep(this UseCaseSystem app, Caller who, Recipe recipe) =>
        app.Through<IRecipeRepository, bool>(async recipes =>
        {
            await recipes.AddAsync(who.HouseholdId, recipe, who.AccountId);
            return true;
        });

    // A picture added the way a person adds one, waited for until its sizes are made.
    public static async Task<RecipePhoto> Photograph(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        byte[]? picture = null
    )
    {
        var photos = new PhotoWorld(app, who, recipe);
        await photos.AddAsync(picture ?? Pictures.Png(400, 300));
        return await photos.SettledAsync(who);
    }

    public static string Stem(Recipe recipe) =>
        $"{string.Join('-', recipe.Title.ToLowerInvariant().Split([' ', '(', ')'], StringSplitOptions.RemoveEmptyEntries))}-{recipe.Id.ToString("N")[..8]}";

    public static async Task<Archived> Download(this UseCaseSystem app, Caller who)
    {
        Archived? read = null;
        await app.Send<Result>(
            new ExportHousehold(who, async (archive, _) => read = await Archived.ReadAsync(archive))
        );
        return read!;
    }

    public static async Task<RecipeFile> Download(
        this UseCaseSystem app,
        Caller who,
        Guid recipeId
    ) => (await app.Send<Result<RecipeFile>>(new ExportRecipe(who, recipeId))).Value;
}
