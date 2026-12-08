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

        await recipes.AddAsync(command.Caller.HouseholdId, built.Value, cancellationToken);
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
            cancellationToken
        )
            ? built
            : Result.Fail<Recipe>(new RecipeChanged());
    }
}
