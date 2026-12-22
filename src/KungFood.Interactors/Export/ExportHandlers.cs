using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Households;
using KungFood.Application.Recipes;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Export;

[WolverineHandler]
public static class ExportHandlers
{
    public static async Task<Result<ExportedRecipeFile>> Handle(
        ExportRecipe query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    ) =>
        await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is { } recipe
            ? Result.Ok(
                new ExportedRecipeFile(
                    $"{ExportNames.MakeSlug(recipe.Title)}.jsonld",
                    RecipeJsonLd.ContentType,
                    RecipeJsonLd.Write(recipe)
                )
            )
            : Result.Fail<ExportedRecipeFile>(new NoSuchRecipe());

    public static async Task<Result> Handle(
        ExportHousehold query,
        IHouseholdRepository households,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookRepository cookbooks,
        ICookLogRepository cookLog,
        IAccountRepository accounts,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await households.FindAsync(householdId, cancellationToken) is not { } household)
            return Result.Fail(new NoSuchHousehold());

        var now = clock.GetUtcNow();
        var entries = new HouseholdArchiveEntries(
            householdId,
            household.Name,
            now,
            recipes,
            photos,
            cookbooks,
            cookLog,
            accounts,
            blobs
        );
        await query.Write(
            new HouseholdArchive($"kung-food-{now:yyyy-MM-dd}.zip", entries.ReadAsync()),
            cancellationToken
        );
        return Result.Ok();
    }
}
