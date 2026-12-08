using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Interactors.Recipes;

/// <summary>Checks the parts of a recipe given by a create or an update and builds the recipe from them.</summary>
internal static class RecipeBuilder
{
    public static Result<Recipe> Build(
        Guid id,
        string? title,
        IReadOnlyList<IngredientGroupDraft> ingredientGroupDrafts,
        IReadOnlyList<StepGroupDraft> stepGroupDrafts,
        RecipeIdentities identities,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        int version
    )
    {
        var cleanTitle = RecipeRules.CleanTitle(title);
        if (Refusal("title", cleanTitle, RecipeRules.TitleMaxLength, required: true) is { } refusal)
            return Result.Fail<Recipe>(refusal);

        var ingredientGroups = new List<IngredientGroup>();
        for (var g = 0; g < ingredientGroupDrafts.Count; g++)
        {
            var built = IngredientGroupOf(
                ingredientGroupDrafts[g],
                $"ingredientGroups[{g}]",
                identities
            );
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            ingredientGroups.Add(built.Value);
        }

        var stepGroups = new List<StepGroup>();
        for (var g = 0; g < stepGroupDrafts.Count; g++)
        {
            var built = StepGroupOf(stepGroupDrafts[g], $"stepGroups[{g}]", identities);
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            stepGroups.Add(built.Value);
        }

        return Result.Ok(
            new Recipe(id, cleanTitle, ingredientGroups, stepGroups, createdAt, updatedAt, version)
        );
    }

    private static Result<IngredientGroup> IngredientGroupOf(
        IngredientGroupDraft draft,
        string at,
        RecipeIdentities identities
    )
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (Refusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<IngredientGroup>(refusal);
        var id = identities.IngredientGroup(draft.Id, at);
        if (id.IsFailed)
            return id.ToResult<IngredientGroup>();

        var lines = new List<IngredientLine>();
        for (var l = 0; l < draft.Lines.Count; l++)
        {
            var built = IngredientLineOf(draft.Lines[l], $"{at}.lines[{l}]", identities);
            if (built.IsFailed)
                return built.ToResult<IngredientGroup>();
            lines.Add(built.Value);
        }
        return Result.Ok(new IngredientGroup(id.Value, name, lines));
    }

    private static Result<IngredientLine> IngredientLineOf(
        IngredientLineDraft draft,
        string at,
        RecipeIdentities identities
    )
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
        if (quantity.IsFailed)
            return quantity.ToResult<IngredientLine>();
        var id = identities.Line(draft.Id, at);
        return id.IsFailed
            ? id.ToResult<IngredientLine>()
            : Result.Ok(new IngredientLine(id.Value, text, quantity.Value, food, note));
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

    private static Result<StepGroup> StepGroupOf(
        StepGroupDraft draft,
        string at,
        RecipeIdentities identities
    )
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (Refusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<StepGroup>(refusal);
        var groupId = identities.StepGroup(draft.Id, at);
        if (groupId.IsFailed)
            return groupId.ToResult<StepGroup>();

        var steps = new List<Step>();
        for (var s = 0; s < draft.Steps.Count; s++)
        {
            var text = draft.Steps[s].Text ?? "";
            if (
                Refusal($"{at}.steps[{s}]", text, RecipeRules.StepTextMaxLength, required: true) is
                { } stepRefusal
            )
                return Result.Fail<StepGroup>(stepRefusal);
            var stepId = identities.Step(draft.Steps[s].Id, $"{at}.steps[{s}]");
            if (stepId.IsFailed)
                return stepId.ToResult<StepGroup>();
            steps.Add(new Step(stepId.Value, text));
        }
        return Result.Ok(new StepGroup(groupId.Value, name, steps));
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
