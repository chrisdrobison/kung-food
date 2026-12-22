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
        IReadOnlyList<IngredientGroupInput> ingredientGroupDrafts,
        IReadOnlyList<StepGroupInput> stepGroupDrafts,
        RecipeIdentities identities,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        int version,
        RecipeFactsInput? facts = null
    )
    {
        var cleanTitle = RecipeRules.CleanTitle(title);
        if (
            FindTextRefusal("title", cleanTitle, RecipeRules.TitleMaxLength, required: true) is
            { } refusal
        )
            return Result.Fail<Recipe>(refusal);

        var ingredientGroups = new List<IngredientGroup>();
        for (var g = 0; g < ingredientGroupDrafts.Count; g++)
        {
            var built = BuildIngredientGroup(
                ingredientGroupDrafts[g],
                $"ingredientGroups[{g}]",
                identities
            );
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            ingredientGroups.Add(built.Value);
        }

        var lineIds = ingredientGroups.SelectMany(g => g.Lines).Select(l => l.Id).ToHashSet();
        var stepGroups = new List<StepGroup>();
        for (var g = 0; g < stepGroupDrafts.Count; g++)
        {
            var built = BuildStepGroup(stepGroupDrafts[g], $"stepGroups[{g}]", identities, lineIds);
            if (built.IsFailed)
                return built.ToResult<Recipe>();
            stepGroups.Add(built.Value);
        }

        return RecipeFactsBuilder.Apply(
            new Recipe(id, cleanTitle, ingredientGroups, stepGroups, createdAt, updatedAt, version),
            facts
        );
    }

    private static Result<IngredientGroup> BuildIngredientGroup(
        IngredientGroupInput draft,
        string at,
        RecipeIdentities identities
    )
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (FindTextRefusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<IngredientGroup>(refusal);
        var id = identities.ClaimIngredientGroupId(draft.Id, at);
        if (id.IsFailed)
            return id.ToResult<IngredientGroup>();

        var lines = new List<IngredientLine>();
        for (var l = 0; l < draft.Lines.Count; l++)
        {
            var built = BuildIngredientLine(draft.Lines[l], $"{at}.lines[{l}]", identities);
            if (built.IsFailed)
                return built.ToResult<IngredientGroup>();
            lines.Add(built.Value);
        }
        return Result.Ok(new IngredientGroup(id.Value, name, lines));
    }

    private static Result<IngredientLine> BuildIngredientLine(
        IngredientLineInput draft,
        string at,
        RecipeIdentities identities
    )
    {
        var text = draft.Text ?? "";
        var food = RecipeRules.CleanOptional(draft.Food);
        var note = RecipeRules.CleanOptional(draft.Note);
        var refusal = FindTextRefusal(
            $"{at}.text",
            text,
            RecipeRules.LineTextMaxLength,
            required: true
        )
            ?? FindTextRefusal($"{at}.food", food, RecipeRules.FoodMaxLength)
            ?? FindTextRefusal($"{at}.note", note, RecipeRules.NoteMaxLength);
        if (refusal is not null)
            return Result.Fail<IngredientLine>(refusal);

        var quantity = BuildQuantity(draft, at);
        if (quantity.IsFailed)
            return quantity.ToResult<IngredientLine>();
        var id = identities.ClaimLineId(draft.Id, at);
        if (id.IsFailed)
            return id.ToResult<IngredientLine>();

        var reference = RecipeRules.CleanOptional(draft.Ref);
        if (FindTextRefusal($"{at}.ref", reference, RecipeRules.LineRefMaxLength) is { } badRef)
            return Result.Fail<IngredientLine>(badRef);
        if (reference is not null && identities.NameLine(reference, id.Value, at) is { } reused)
            return Result.Fail<IngredientLine>(reused);
        return Result.Ok(
            new IngredientLine(id.Value, text, quantity.Value, food, note)
            {
                SubRecipeId = draft.SubRecipeId,
            }
        );
    }

    private static Result<Quantity?> BuildQuantity(IngredientLineInput draft, string at)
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

    private static Result<StepGroup> BuildStepGroup(
        StepGroupInput draft,
        string at,
        RecipeIdentities identities,
        IReadOnlySet<Guid> lineIds
    )
    {
        var name = RecipeRules.CleanOptional(draft.Name);
        if (FindTextRefusal($"{at}.name", name, RecipeRules.GroupNameMaxLength) is { } refusal)
            return Result.Fail<StepGroup>(refusal);
        var groupId = identities.ClaimStepGroupId(draft.Id, at);
        if (groupId.IsFailed)
            return groupId.ToResult<StepGroup>();

        var steps = new List<Step>();
        for (var s = 0; s < draft.Steps.Count; s++)
        {
            var text = draft.Steps[s].Text ?? "";
            if (
                FindTextRefusal(
                    $"{at}.steps[{s}]",
                    text,
                    RecipeRules.StepTextMaxLength,
                    required: true
                ) is
                { } stepRefusal
            )
                return Result.Fail<StepGroup>(stepRefusal);
            var stepId = identities.ClaimStepId(draft.Steps[s].Id, $"{at}.steps[{s}]");
            if (stepId.IsFailed)
                return stepId.ToResult<StepGroup>();
            var links = BuildLinks(
                text,
                draft.Steps[s].Links ?? [],
                $"{at}.steps[{s}]",
                identities,
                lineIds
            );
            if (links.IsFailed)
                return links.ToResult<StepGroup>();
            steps.Add(new Step(stepId.Value, text, links.Value));
        }
        return Result.Ok(new StepGroup(groupId.Value, name, steps));
    }

    private static Result<IReadOnlyList<IngredientLink>> BuildLinks(
        string text,
        IReadOnlyList<StepLinkInput> drafts,
        string at,
        RecipeIdentities identities,
        IReadOnlySet<Guid> lineIds
    )
    {
        var links = new List<IngredientLink>();
        for (var i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            var where = $"{at}.links[{i}]";
            var reference = RecipeRules.CleanOptional(draft.LineRef);
            if ((draft.LineId is null) == (reference is null))
                return Fail($"{where}.lineId", "needs exactly one of lineId and lineRef");

            var lineId = draft.LineId;
            if (reference is not null && (lineId = identities.FindLineIdByRef(reference)) is null)
                return Fail($"{where}.lineRef", "is not the ref of a line in this request");
            if (draft.Start is null)
                return Fail($"{where}.start", "is missing");
            if (draft.Length is null)
                return Fail($"{where}.length", "is missing");
            links.Add(new IngredientLink(lineId!.Value, draft.Start.Value, draft.Length.Value));
        }

        if (RecipeRules.FindFirstLinkProblem(text, links, lineIds) is { } problem)
            return Fail($"{at}.links[{problem.Index}].{problem.Member}", problem.Reason);
        return Result.Ok<IReadOnlyList<IngredientLink>>([.. links.OrderBy(l => l.Start)]);

        static Result<IReadOnlyList<IngredientLink>> Fail(string field, string reason) =>
            Result.Fail<IReadOnlyList<IngredientLink>>(new RecipeInvalid(field, reason));
    }

    private static RecipeInvalid? FindTextRefusal(
        string field,
        string? text,
        int maxLength,
        bool required = false
    ) =>
        required && string.IsNullOrWhiteSpace(text) ? new RecipeInvalid(field, "is missing")
        : text?.Length > maxLength ? new RecipeInvalid(field, $"is over {maxLength} characters")
        : null;
}
