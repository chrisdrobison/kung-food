using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;

namespace KungFood.Interactors.Recipes;

/// <summary>Hands out the ids of a recipe's parts: a part that names an id of the recipe keeps it, one that names none gets a new one.</summary>
internal sealed class RecipeIdentities
{
    private readonly HashSet<Guid> _ingredientGroups;
    private readonly HashSet<Guid> _lines;
    private readonly HashSet<Guid> _stepGroups;
    private readonly HashSet<Guid> _steps;
    private readonly HashSet<Guid> _claimed = [];
    private readonly Dictionary<string, Guid> _lineRefs = new(StringComparer.Ordinal);

    private RecipeIdentities(Recipe? existing)
    {
        _ingredientGroups = [.. existing?.IngredientGroups.Select(g => g.Id) ?? []];
        _lines = [.. existing?.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id) ?? []];
        _stepGroups = [.. existing?.StepGroups.Select(g => g.Id) ?? []];
        _steps = [.. existing?.StepGroups.SelectMany(g => g.Steps).Select(s => s.Id) ?? []];
    }

    public static RecipeIdentities CreateForNewRecipe() => new(null);

    public static RecipeIdentities CreateForExisting(Recipe existing) => new(existing);

    public Result<Guid> ClaimIngredientGroupId(Guid? id, string at) =>
        Claim(_ingredientGroups, id, at);

    public Result<Guid> ClaimLineId(Guid? id, string at) => Claim(_lines, id, at);

    public RecipeInvalid? NameLine(string reference, Guid id, string at) =>
        _lineRefs.TryAdd(reference, id)
            ? null
            : new RecipeInvalid($"{at}.ref", "is used more than once");

    public Guid? FindLineIdByRef(string reference) =>
        _lineRefs.TryGetValue(reference, out var id) ? id : null;

    public Result<Guid> ClaimStepGroupId(Guid? id, string at) => Claim(_stepGroups, id, at);

    public Result<Guid> ClaimStepId(Guid? id, string at) => Claim(_steps, id, at);

    private Result<Guid> Claim(HashSet<Guid> known, Guid? id, string at)
    {
        if (id is null)
            return Result.Ok(Guid.CreateVersion7());
        if (!known.Contains(id.Value))
            return Result.Fail<Guid>(new RecipeInvalid($"{at}.id", "is not an id of this recipe"));
        return _claimed.Add(id.Value)
            ? Result.Ok(id.Value)
            : Result.Fail<Guid>(new RecipeInvalid($"{at}.id", "is used more than once"));
    }
}
