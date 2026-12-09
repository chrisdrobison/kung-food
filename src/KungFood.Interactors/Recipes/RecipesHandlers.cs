using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

[WolverineHandler]
public static class RecipesHandlers
{
    public static Task<IReadOnlyList<RecipeListing>> Handle(
        ListRecipes query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    ) => recipes.ListAsync(query.Caller.HouseholdId, cancellationToken);

    public static async Task<Result<Recipe>> Handle(
        GetRecipe query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    ) =>
        await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is { } recipe
            ? Result.Ok(recipe)
            : Result.Fail<Recipe>(new NoSuchRecipe());

    public static async Task<Result<Recipe>> Handle(
        CreateRecipe command,
        IRecipeRepository recipes,
        IImportRepository imports,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        Import? import = null;
        if (command.ImportId is { } importId)
        {
            import = await imports.FindAsync(householdId, importId, cancellationToken);
            if (import is null)
                return Result.Fail<Recipe>(new NoSuchImport());
            if (import.Status == ImportStatus.Saved)
                return Result.Fail<Recipe>(new ImportAlreadySaved());
            if (import is not { Status: ImportStatus.Drafted, Draft: not null, Snapshot: not null })
                return Result.Fail<Recipe>(new ImportHasNoDraft());
            if (import.Draft!.HasAiMarks && !command.AiReviewed)
                return Result.Fail<Recipe>(new ImportNeedsAiReview());
        }

        var now = clock.GetUtcNow();
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.ForNew(),
            now,
            now,
            1
        );
        if (built.IsFailed)
            return built;

        var recipe = built.Value;
        if (import is not null)
        {
            recipe = recipe with
            {
                Provenance = new RecipeProvenance(
                    import.Snapshot!.FinalUrl,
                    import.Draft!.Method,
                    import.Id,
                    import.Snapshot.FetchedAt,
                    IngredientLineParser.Version,
                    import.Draft.AiModels.Count > 0
                        ? string.Join(", ", import.Draft.AiModels)
                        : null,
                    import.FileName
                ),
            };
            if (!await imports.MarkSavedAsync(householdId, import.Id, recipe.Id, cancellationToken))
                return Result.Fail<Recipe>(new ImportAlreadySaved());
        }

        await recipes.AddAsync(householdId, recipe, command.Caller.AccountId, cancellationToken);
        return Result.Ok(recipe);
    }

    public static async Task<Result<Recipe>> Handle(
        UpdateRecipe command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (command.Version is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (command.Version != current.Version)
            return Result.Fail<Recipe>(new RecipeChanged());

        var built = RecipeBuilder.Build(
            current.Id,
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.Of(current),
            current.CreatedAt,
            clock.GetUtcNow(),
            current.Version + 1
        );
        if (built.IsFailed)
            return built;

        var updated = built.Value with { Provenance = current.Provenance };
        return await recipes.ReplaceAsync(
            householdId,
            updated,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(updated)
            : Result.Fail<Recipe>(new RecipeChanged());
    }

    public static async Task<Result> Handle(
        DeleteRecipe command,
        IRecipeRepository recipes,
        IImportRepository imports,
        IBlobStore blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var import = await imports.FindByRecipeAsync(
            householdId,
            command.RecipeId,
            cancellationToken
        );
        var removed = await recipes.RemoveAsync(householdId, command.RecipeId, cancellationToken);
        var marked =
            import is not null
            && await imports.MarkRecipeDeletedAsync(
                householdId,
                import.Id,
                command.Caller.AccountId,
                clock.GetUtcNow(),
                cancellationToken
            );
        if (!removed && !marked)
            return Result.Fail(new NoSuchRecipe());

        if (marked && import!.Snapshot is { } snapshot)
        {
            try
            {
                await blobs.RemoveAsync(householdId, snapshot.Blob, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                logs.CreateLogger("KungFood.Recipes")
                    .LogError(
                        failure,
                        "The snapshot {Blob} of import {ImportId} was not removed after its recipe was deleted.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        return Result.Ok();
    }

    public static async Task<Result<IReadOnlyList<RecipeVersionListing>>> Handle(
        ListRecipeVersions query,
        IRecipeRepository recipes,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeVersionListing>>(new NoSuchRecipe());

        var saves = await recipes.ListVersionsAsync(householdId, query.RecipeId, cancellationToken);
        var names = new Dictionary<Guid, string?>();
        foreach (var account in saves.Select(s => s.SavedBy).Distinct())
            names[account] = (await accounts.FindAsync(account, cancellationToken))?.DisplayName;

        return Result.Ok<IReadOnlyList<RecipeVersionListing>>([
            .. saves.Select(s => new RecipeVersionListing(
                s.Version,
                s.SavedBy,
                names[s.SavedBy],
                s.SavedAt
            )),
        ]);
    }

    public static async Task<Result<IReadOnlyList<RecipeChange>>> Handle(
        CompareRecipeVersions query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipe());

        var from = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.From,
            cancellationToken
        );
        var to = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.To,
            cancellationToken
        );
        return from is null || to is null
            ? Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipeVersion())
            : Result.Ok(RecipeDiff.Between(from, to));
    }

    public static async Task<Result<Recipe>> Handle(
        RestoreRecipeVersion command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (command.ExpectedVersion is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (command.ExpectedVersion != current.Version)
            return Result.Fail<Recipe>(new RecipeChanged());
        if (
            await recipes.FindVersionAsync(
                householdId,
                command.RecipeId,
                command.Version,
                cancellationToken
            )
            is not { } saved
        )
            return Result.Fail<Recipe>(new NoSuchRecipeVersion());

        var restored = saved with
        {
            CreatedAt = current.CreatedAt,
            UpdatedAt = clock.GetUtcNow(),
            Version = current.Version + 1,
            Provenance = current.Provenance,
        };
        return await recipes.ReplaceAsync(
            householdId,
            restored,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(restored)
            : Result.Fail<Recipe>(new RecipeChanged());
    }
}
