using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Cookbooks;

[WolverineHandler]
public static class CookbooksHandlers
{
    public static async Task<IReadOnlyList<CookbookListing>> Handle(
        ListCookbooks query,
        ICookbookRepository cookbooks,
        CancellationToken cancellationToken
    ) => await cookbooks.ListAsync(query.Caller.HouseholdId, cancellationToken);

    public static async Task<Result<CookbookContents>> Handle(
        GetCookbook query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<CookbookContents>(new NoSuchCookbook());

        var byId = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        return Result.Ok(
            new CookbookContents(
                cookbook,
                [
                    .. cookbook
                        .RecipeIds.Where(byId.ContainsKey)
                        .Select(id =>
                            photoOf.TryGetValue(id, out var photo)
                                ? byId[id] with
                                {
                                    Photo = photo,
                                }
                                : byId[id]
                        ),
                ]
            )
        );
    }

    public static async Task<Result<Cookbook>> Handle(
        CreateCookbook command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (Refusal(command.Name, command.Description) is { } refusal)
            return Result.Fail<Cookbook>(refusal);

        var now = clock.GetUtcNow();
        var cookbook = new Cookbook(
            Guid.CreateVersion7(),
            CookbookRules.CleanName(command.Name),
            CookbookRules.CleanDescription(command.Description),
            now,
            now,
            []
        );
        return
            await cookbooks.FindIdByNameKeyAsync(householdId, cookbook.NameKey, cancellationToken)
                is not null
            || !await cookbooks.AddAsync(householdId, cookbook, cancellationToken)
            ? Result.Fail<Cookbook>(new CookbookNameTaken())
            : Result.Ok(cookbook);
    }

    public static async Task<Result<Cookbook>> Handle(
        UpdateCookbook command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Cookbook>(new NoSuchCookbook());
        if (Refusal(command.Name, command.Description) is { } refusal)
            return Result.Fail<Cookbook>(refusal);

        var updated = current with
        {
            Name = CookbookRules.CleanName(command.Name),
            Description = CookbookRules.CleanDescription(command.Description),
            UpdatedAt = clock.GetUtcNow(),
        };
        var holder = await cookbooks.FindIdByNameKeyAsync(
            householdId,
            updated.NameKey,
            cancellationToken
        );
        return
            (holder is not null && holder != current.Id)
            || !await cookbooks.UpdateDetailsAsync(householdId, updated, cancellationToken)
            ? Result.Fail<Cookbook>(new CookbookNameTaken())
            : Result.Ok(updated);
    }

    public static async Task<Result> Handle(
        DeleteCookbook command,
        ICookbookRepository cookbooks,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.RemoveAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbook());

    public static async Task<Result> Handle(
        AddRecipeToCookbook command,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Result.Fail(new NoSuchRecipe());
        if (cookbook.RecipeIds.Contains(command.RecipeId))
            return Result.Ok();
        if (cookbook.RecipeIds.Count >= CookbookRules.MaxRecipes)
            return Result.Fail(new CookbookFull(CookbookRules.MaxRecipes));

        await cookbooks.AddRecipeAsync(
            householdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        RemoveRecipeFromCookbook command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!cookbook.RecipeIds.Contains(command.RecipeId))
            return Result.Ok();

        await cookbooks.RemoveRecipeAsync(
            householdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        SetCookbookOrder command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!CookbookRules.IsReorderingOf(command.RecipeIds, cookbook.RecipeIds))
            return Result.Fail(new CookbookOrderMismatch());

        await cookbooks.SetOrderAsync(
            householdId,
            command.CookbookId,
            command.RecipeIds,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result<IReadOnlyList<CookbookRef>>> Handle(
        ListCookbooksOfRecipe query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        return await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken)
            ? Result.Ok(
                await cookbooks.ListForRecipeAsync(householdId, query.RecipeId, cancellationToken)
            )
            : Result.Fail<IReadOnlyList<CookbookRef>>(new NoSuchRecipe());
    }

    private static Error? Refusal(string? name, string? description)
    {
        if (CookbookRules.NameProblem(CookbookRules.CleanName(name)) is { } problem)
            return new CookbookNameInvalid(problem);
        return
            CookbookRules.CleanDescription(description)
                is { Length: > CookbookRules.DescriptionMaxLength }
            ? new CookbookDescriptionTooLong(CookbookRules.DescriptionMaxLength)
            : null;
    }
}
