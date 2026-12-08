using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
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
        var title = RecipeRules.CleanTitle(command.Title);
        if (Refusal("title", title, RecipeRules.TitleMaxLength, required: true) is { } refusal)
            return Result.Fail<Recipe>(refusal);

        var ingredientGroups = new List<IngredientGroup>();
        for (var g = 0; g < command.IngredientGroups.Count; g++)
        {
            var built = IngredientGroupOf(command.IngredientGroups[g], $"ingredientGroups[{g}]");
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            ingredientGroups.Add(built.Value);
        }

        var stepGroups = new List<StepGroup>();
        for (var g = 0; g < command.StepGroups.Count; g++)
        {
            var built = StepGroupOf(command.StepGroups[g], $"stepGroups[{g}]");
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            stepGroups.Add(built.Value);
        }

        var recipe = new Recipe(
            Guid.CreateVersion7(),
            title,
            ingredientGroups,
            stepGroups,
            clock.GetUtcNow()
        );
        await recipes.AddAsync(command.Caller.HouseholdId, recipe, cancellationToken);
        return Result.Ok(recipe);
    }

    private static Result<IngredientGroup> IngredientGroupOf(IngredientGroupDraft draft, string at)
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (Refusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<IngredientGroup>(refusal);

        var lines = new List<IngredientLine>();
        for (var l = 0; l < draft.Lines.Count; l++)
        {
            var built = IngredientLineOf(draft.Lines[l], $"{at}.lines[{l}]");
            if (built.IsFailed)
                return built.ToResult<IngredientGroup>();
            lines.Add(built.Value);
        }
        return Result.Ok(new IngredientGroup(Guid.CreateVersion7(), name, lines));
    }

    private static Result<IngredientLine> IngredientLineOf(IngredientLineDraft draft, string at)
    {
        var text = draft.Text ?? "";
        var food = RecipeRules.CleanOptional(draft.Food);
        var note = RecipeRules.CleanOptional(draft.Note);
        var refusal = Refusal($"{at}.text", text, RecipeRules.LineTextMaxLength, required: true)
            ?? Refusal($"{at}.food", food, RecipeRules.FoodMaxLength)
            ?? Refusal($"{at}.note", note, RecipeRules.NoteMaxLength);
        if (refusal is not null)
            return Result.Fail<IngredientLine>(refusal);

        var quantity = QuantityOf(draft, at);
        return quantity.IsFailed
            ? quantity.ToResult<IngredientLine>()
            : Result.Ok(
                new IngredientLine(Guid.CreateVersion7(), text, quantity.Value, food, note)
            );
    }

    private static Result<Quantity?> QuantityOf(IngredientLineDraft draft, string at)
    {
        var unitCode = RecipeRules.CleanOptional(draft.Unit);
        Unit? unit = null;
        if (unitCode is not null && (unit = Unit.Find(unitCode)) is null)
            return Result.Fail<Quantity?>(new RecipeInvalid($"{at}.unit", "is not a known unit"));

        if (draft.Numerator is null && draft.Denominator is null)
        {
            if (draft.NumeratorTo is not null || draft.DenominatorTo is not null)
                return Result.Fail<Quantity?>(
                    new RecipeInvalid($"{at}.quantityTo", "needs a quantity to range from")
                );
            return unit is null
                ? Result.Ok<Quantity?>(null)
                : Result.Fail<Quantity?>(new RecipeInvalid($"{at}.unit", "needs a quantity"));
        }

        if (draft.Numerator is not >= 0 || draft.Denominator is not > 0)
            return Result.Fail<Quantity?>(
                new RecipeInvalid(
                    $"{at}.quantity",
                    "needs a numerator of 0 or more and a denominator above 0"
                )
            );

        var lo = new Rational(draft.Numerator.Value, draft.Denominator.Value);
        if (draft.NumeratorTo is null && draft.DenominatorTo is null)
            return Result.Ok<Quantity?>(Quantity.Exact(lo, unit));

        if (draft.NumeratorTo is not >= 0 || draft.DenominatorTo is not > 0)
            return Result.Fail<Quantity?>(
                new RecipeInvalid(
                    $"{at}.quantityTo",
                    "needs a numerator of 0 or more and a denominator above 0"
                )
            );

        var hi = new Rational(draft.NumeratorTo.Value, draft.DenominatorTo.Value);
        return hi < lo
            ? Result.Fail<Quantity?>(
                new RecipeInvalid($"{at}.quantityTo", "is below the quantity it ranges from")
            )
            : Result.Ok<Quantity?>(Quantity.Range(lo, hi, unit));
    }

    private static Result<StepGroup> StepGroupOf(StepGroupDraft draft, string at)
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (Refusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<StepGroup>(refusal);

        var steps = new List<Step>();
        for (var s = 0; s < draft.Steps.Count; s++)
        {
            var text = draft.Steps[s] ?? "";
            if (
                Refusal($"{at}.steps[{s}]", text, RecipeRules.StepTextMaxLength, required: true) is
                { } stepRefusal
            )
                return Result.Fail<StepGroup>(stepRefusal);
            steps.Add(new Step(Guid.CreateVersion7(), text));
        }
        return Result.Ok(new StepGroup(Guid.CreateVersion7(), name, steps));
    }

    private static RecipeInvalid? Refusal(
        string field,
        string? text,
        int maxLength,
        bool required = false
    ) =>
        required && string.IsNullOrWhiteSpace(text) ? new RecipeInvalid(field, "is missing")
        : text?.Length > maxLength ? new RecipeInvalid(field, $"is over {maxLength} characters")
        : null;
}
