using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class RecipeMapping
{
    public static RecipeDetail ToDetail(this Domain.Recipes.Recipe recipe) =>
        new(
            recipe.Id,
            recipe.Title,
            recipe.CreatedAt,
            recipe.UpdatedAt,
            recipe.Version,
            [
                .. recipe.IngredientGroups.Select(g => new IngredientGroupDetail(
                    g.Id,
                    g.Name,
                    [.. g.Lines.Select(ToDetail)]
                )),
            ],
            [
                .. recipe.StepGroups.Select(g => new StepGroupDetail(
                    g.Id,
                    g.Name,
                    [.. g.Steps.Select(ToDetail)]
                )),
            ],
            recipe.Provenance is { } provenance
                ? new RecipeProvenanceDetail(
                    provenance.SourceUrl?.AbsoluteUri,
                    Enum.Parse<ImportDraftMethod>(provenance.Method.ToString()),
                    provenance.ImportId,
                    provenance.ImportedAt,
                    provenance.ParserVersion,
                    provenance.AiModel,
                    Enum.Parse<RecipeSourceKind>(provenance.Kind.ToString()),
                    provenance.FileName,
                    provenance.AssistantTokenName,
                    provenance.DriveFileId
                )
                : null,
            recipe.Photo?.ToDetail(),
            recipe.Yield?.ToDetail(),
            recipe.PrepMinutes,
            recipe.CookMinutes,
            recipe.TotalMinutes,
            recipe.Notes.Count > 0 ? recipe.Notes : null,
            recipe.Tags.Count > 0 ? recipe.Tags : null,
            recipe.CookLog?.ToDetail(),
            recipe.FoodConflicts is { } conflicts ? [.. conflicts.Select(c => c.ToDetail())] : null,
            recipe.CopiedFrom is { } copiedFrom
                ? new RecipeCopyOriginDetail(
                    copiedFrom.HouseholdName,
                    copiedFrom.CookbookId,
                    copiedFrom.RecipeId,
                    copiedFrom.CopiedAt
                )
                : null,
            recipe.Nutrition?.ToDetail()
        );

    private static NutritionDetail? ToDetail(this Domain.Recipes.RecipeNutrition nutrition)
    {
        var nutrients = nutrition
            .Nutrients.Select(n =>
                TryFraction(n.Amount) is { } amount
                    ? new NutrientDetail(
                        NutrientKeys.GetKey(n.Nutrient),
                        amount,
                        NutritionLabel.FormatAmount(n.Nutrient, n.Amount),
                        n.Partial
                    )
                    : null
            )
            .ToList();
        if (nutrients.Contains(null))
            return null;
        return new NutritionDetail(
            nutrition.Basis == Domain.Recipes.NutritionBasis.Serving
                ? NutritionBasis.Serving
                : NutritionBasis.Recipe,
            nutrition.Servings is { } servings ? TryFraction(servings) : null,
            nutrition.Counted,
            nutrition.Lines,
            nutrition.NotCounted,
            [.. nutrients.Select(n => n!)]
        );
    }

    internal static YieldDetail ToDetail(this Domain.Recipes.RecipeYield yield) =>
        new(
            yield.Amount is { } amount ? ToFraction(amount) : null,
            yield.AmountTo is { } amountTo ? ToFraction(amountTo) : null,
            yield.Unit
        );

    private static Fraction ToFraction(Rational amount) =>
        new((long)amount.Numerator, (long)amount.Denominator);

    private static RecipeFactsInput ToFacts(
        YieldDetail? yield,
        int? prepMinutes,
        int? cookMinutes,
        int? totalMinutes,
        IReadOnlyList<string>? notes,
        IReadOnlyList<string>? tags
    ) =>
        new(
            yield is null
                ? null
                : new YieldInput(
                    yield.Amount?.Numerator,
                    yield.Amount?.Denominator,
                    yield.AmountTo?.Numerator,
                    yield.AmountTo?.Denominator,
                    yield.Unit
                ),
            prepMinutes,
            cookMinutes,
            totalMinutes,
            notes,
            tags
        );

    internal static StepDetail ToDetail(this Domain.Recipes.Step step) =>
        new(
            step.Id,
            step.Text,
            [.. step.Links.Select(l => new IngredientLinkDetail(l.LineId, l.Start, l.Length))]
        );

    private static StepLinkInput ToDraft(StepLinkRequest link) =>
        new(link.LineId, link.LineRef, link.Start, link.Length);

    private static IReadOnlyList<StepLinkInput> ToDrafts(IReadOnlyList<StepLinkRequest>? links) =>
        [.. (links ?? []).Select(ToDraft)];

    public static RecipeListItem ToListItem(this Domain.Recipes.RecipeListing listing) =>
        new(
            listing.Id,
            listing.Title,
            listing.CreatedAt,
            [.. listing.Tags ?? []],
            listing.Photo?.ToDetail(),
            listing.Match is { } match
                ? new RecipeMatchDetail(
                    Enum.Parse<RecipeMatchKind>(match.Kind.ToString()),
                    match.Text
                )
                : null,
            listing.LastCookedOn,
            listing.ShownMinutes,
            listing.Verdicts is { } verdicts
                ?
                [
                    .. verdicts.Select(v => new RecipeListVerdictDetail(
                        v.EaterId,
                        v.EaterName,
                        Enum.Parse<CookLogVerdictKind>(v.Verdict.ToString()),
                        v.CookedOn
                    )),
                ]
                : null,
            listing.CookbookIds
        );

    public static CreateRecipe ToCommand(this NewRecipe request, Domain.Households.Caller caller) =>
        new(
            caller,
            request.Title,
            [
                .. (request.IngredientGroups ?? []).Select(g => new IngredientGroupInput(
                    g.Name,
                    [.. (g.Lines ?? []).Select(ToDraft)]
                )),
            ],
            [
                .. (request.StepGroups ?? []).Select(g => new StepGroupInput(
                    g.Name,
                    [.. (g.Steps ?? []).Select(s => new StepInput(s.Text, null, ToDrafts(s.Links)))]
                )),
            ],
            request.ImportId,
            request.KeepPhoto is not false,
            ToFacts(
                request.Yield,
                request.PrepMinutes,
                request.CookMinutes,
                request.TotalMinutes,
                request.Notes,
                request.Tags
            )
        );

    public static UpdateRecipe ToCommand(
        this RecipeUpdate request,
        Domain.Households.Caller caller,
        Guid recipeId
    ) =>
        new(
            caller,
            recipeId,
            request.Version,
            request.Title,
            [
                .. (request.IngredientGroups ?? []).Select(g => new IngredientGroupInput(
                    g.Name,
                    [.. (g.Lines ?? []).Select(ToDraft)],
                    g.Id
                )),
            ],
            [
                .. (request.StepGroups ?? []).Select(g => new StepGroupInput(
                    g.Name,
                    [
                        .. (g.Steps ?? []).Select(s => new StepInput(
                            s.Text,
                            s.Id,
                            ToDrafts(s.Links)
                        )),
                    ],
                    g.Id
                )),
            ],
            ToFacts(
                request.Yield,
                request.PrepMinutes,
                request.CookMinutes,
                request.TotalMinutes,
                request.Notes,
                request.Tags
            )
        );

    internal static IngredientLineDetail ToDetail(this Domain.Recipes.IngredientLine line) =>
        new(
            line.Id,
            line.Text,
            line.Quantity is { } quantity
                ? new Fraction((long)quantity.Lo.Numerator, (long)quantity.Lo.Denominator)
                : null,
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            line.Quantity is { Kind: QuantityKind.Range, Hi: { } hi }
                ? new Fraction((long)hi.Numerator, (long)hi.Denominator)
                : null,
            line.KnownFood?.ToDetail(),
            line.EstimatedWeight is { } weight ? ToWeightDetail(weight) : null,
            line.SubRecipeId is { } subRecipeId
                ? new SubRecipeDetail(
                    subRecipeId,
                    line.SubRecipeTitle ?? "",
                    line.SubRecipeScale is { } scale ? TryFraction(scale) : null
                )
                : null
        );

    private static IngredientWeightDetail? ToWeightDetail(FoodWeight weight) =>
        weight.Basis is { } basis
        && TryFraction(weight.Grams) is { } grams
        && TryFraction(basis.Grams) is { } basisGrams
        && (weight.GramsTo is null || TryFraction(weight.GramsTo.Value) is not null)
            ? new IngredientWeightDetail(
                grams,
                weight.GramsTo is { } to ? TryFraction(to) : null,
                weight.Source == WeightSource.Household ? "household" : "usda",
                weight.Source == WeightSource.Usda,
                new WeightBasisDetail(basis.Measure, basis.Preparation, basisGrams)
            )
            : null;

    private static Fraction? TryFraction(Rational amount) =>
        amount.Numerator <= long.MaxValue && amount.Denominator <= long.MaxValue
            ? new Fraction((long)amount.Numerator, (long)amount.Denominator)
            : null;

    private static IngredientLineInput ToDraft(NewIngredientLine line) =>
        new(
            line.Text,
            line.Quantity?.Numerator,
            line.Quantity?.Denominator,
            line.Unit,
            line.Food,
            line.Note,
            line.QuantityTo?.Numerator,
            line.QuantityTo?.Denominator,
            Ref: line.Ref,
            SubRecipeId: line.SubRecipeId
        );

    private static IngredientLineInput ToDraft(IngredientLineUpdate line) =>
        new(
            line.Text,
            line.Quantity?.Numerator,
            line.Quantity?.Denominator,
            line.Unit,
            line.Food,
            line.Note,
            line.QuantityTo?.Numerator,
            line.QuantityTo?.Denominator,
            line.Id,
            line.Ref,
            line.SubRecipeId
        );
}
