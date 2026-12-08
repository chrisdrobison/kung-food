using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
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
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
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

        await recipes.AddAsync(
            command.Caller.HouseholdId,
            built.Value,
            command.Caller.AccountId,
            cancellationToken
        );
        return built;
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

        return await recipes.ReplaceAsync(
            householdId,
            built.Value,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? built
            : Result.Fail<Recipe>(new RecipeChanged());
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
