using KungFood.Application.Planning;
using KungFood.Contracts;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class WeekPlanMapping
{
    public static WeekPlanDetail ToDetail(this WeekPlanView view) =>
        new(
            view.Monday,
            [.. view.Eaters.Select(e => new PlannedEaterDetail(e.Id, e.Name))],
            [.. view.Meals.Select(ToDetail)],
            view.AddedToShoppingAt
        );

    public static WeekAddedToShoppingListDetail ToDetail(this WeekAddedToShoppingList added) =>
        new(
            added.Recipes.Count,
            added.ReplacedRecipeIds,
            added.List.Version,
            added.Week.ToDetail(),
            [.. added.LeftOut.Select(f => new LeftOutFoodDetail(f.Name, f.Low))]
        );

    public static WeekShoppingPreviewDetail ToDetail(this WeekShoppingPreview preview) =>
        new(
            preview.List.ToDetail(),
            preview.Changed,
            preview.ChangedByRecipe,
            [
                .. preview.Things.Select(a => new ThingsToBuyDetail(
                    [
                        .. a.Things.Select(t => new ThingToBuyDetail(
                            t.Text,
                            ShoppingMapping.ToDetail(t.Amount),
                            t.LineIds,
                            t.FoodId
                        )),
                    ],
                    a.Aisle?.ToString()
                )),
            ],
            preview.Stocked,
            [.. preview.LeftOut.Select(f => new LeftOutFoodDetail(f.Name, f.Low))]
        );

    public static WeekProposalDetail ToDetail(this WeekProposal proposal) =>
        new(
            [
                .. proposal.Days.Select(d => new ProposedDayDetail(
                    d.Day,
                    d.Pick is { } pick ? ToDetail(pick) : null,
                    [.. d.Alternates.Select(ToDetail)],
                    [.. d.Eaters.Select(e => new PlannedEaterDetail(e.Id, e.Name))],
                    d.BudgetMinutes,
                    d.Locked,
                    d.Scale,
                    d.Leftovers is { } of
                        ? new ProposedLeftoversDetail(of.SourceDay, of.RecipeId, of.Title)
                        : null
                )),
            ],
            proposal.LeftOut,
            [.. (proposal.Preferences ?? []).Select(ToDetail)]
        );

    public static WeekWishesDetail ToDetail(this WeekWishes wishes) =>
        new(
            [.. wishes.Preferences.Select(p => ToDetail(p, false, null))],
            [.. wishes.NightLimits.Select(l => new WishNightLimitDetail(l.Day, l.Minutes))],
            wishes.NotUnderstood,
            [
                .. wishes.Contradictions.Select(c => new WishConflictDetail(
                    c.Kind switch
                    {
                        WishContradictionKind.SameDay => WishConflictKind.SameDay,
                        WishContradictionKind.FoodBoth => WishConflictKind.FoodBoth,
                        WishContradictionKind.TooManyNights => WishConflictKind.TooManyNights,
                        _ => WishConflictKind.MinAboveMax,
                    },
                    c.Preferences
                )),
            ]
        );

    private static ProposalPreferenceDetail ToDetail(PreferenceOutcome outcome) =>
        ToDetail(outcome.Preference, outcome.Met, outcome.Found);

    private static ProposalPreferenceDetail ToDetail(WeekPreference p, bool met, int? found)
    {
        return new(
            p.Kind switch
            {
                PreferenceKind.Nights => ProposalPreferenceKind.Nights,
                PreferenceKind.Day => ProposalPreferenceKind.Day,
                PreferenceKind.UseFood => ProposalPreferenceKind.UseFood,
                _ => ProposalPreferenceKind.AvoidFood,
            },
            p.Meal is { } meal
                ? meal.Type switch
                {
                    MealKindType.Tag => new ProposalMealKind(Tag: meal.Tag),
                    MealKindType.Group => new ProposalMealKind(
                        Group: ToProteinGroup(meal.Group!.Value)
                    ),
                    _ => new ProposalMealKind(Meatless: true),
                }
                : null,
            p.Kind == PreferenceKind.Nights ? p.Min : null,
            p.Max,
            p.Day,
            p.FoodId,
            p.FoodName,
            met,
            found
        );
    }

    public static WeekPreference ToPreference(this ProposalPreferenceRequest request) =>
        new(
            request.Kind switch
            {
                ProposalPreferenceKind.Nights => PreferenceKind.Nights,
                ProposalPreferenceKind.Day => PreferenceKind.Day,
                ProposalPreferenceKind.UseFood => PreferenceKind.UseFood,
                _ => PreferenceKind.AvoidFood,
            },
            request.Meal is { } meal ? ToMealKind(meal) : null,
            request.Min ?? 0,
            request.Max,
            request.Day,
            request.FoodId
        );

    public static PantryFirst ToPantryFirst(this ProposalPantryFirst? setting) =>
        setting switch
        {
            ProposalPantryFirst.Some => PantryFirst.Some,
            ProposalPantryFirst.Most => PantryFirst.Most,
            _ => PantryFirst.Off,
        };

    /// <summary>The domain meal kind; an empty tag, which Domain refuses, unless exactly one is named.</summary>
    private static MealKind ToMealKind(ProposalMealKind meal) =>
        (meal.Tag is not null, meal.Group is not null, meal.Meatless == true) switch
        {
            (true, false, false) => MealKind.FromTag(meal.Tag!),
            (false, true, false) => MealKind.FromGroup(ToCategory(meal.Group!.Value)),
            (false, false, true) => MealKind.Meatless,
            _ => new MealKind(MealKindType.Tag),
        };

    private static FoodCategory ToCategory(ProteinGroup group) =>
        group switch
        {
            ProteinGroup.Meat => FoodCategory.Meat,
            ProteinGroup.Poultry => FoodCategory.Poultry,
            ProteinGroup.Seafood => FoodCategory.Seafood,
            ProteinGroup.Legume => FoodCategory.Legume,
            _ => FoodCategory.Egg,
        };

    private static ProteinGroup ToProteinGroup(FoodCategory category) =>
        category switch
        {
            FoodCategory.Meat => ProteinGroup.Meat,
            FoodCategory.Poultry => ProteinGroup.Poultry,
            FoodCategory.Seafood => ProteinGroup.Seafood,
            FoodCategory.Legume => ProteinGroup.Legume,
            _ => ProteinGroup.Egg,
        };

    private static ProposedRecipeDetail ToDetail(ProposedRecipe recipe) =>
        new(recipe.RecipeId, recipe.Title, recipe.Reasons);

    public static AddPlannedMeal ToCommand(
        this NewPlannedMeal request,
        Domain.Households.Caller caller,
        DateOnly monday
    ) =>
        new(
            caller,
            monday,
            request.Day,
            request.Kind switch
            {
                PlannedMealType.Recipe => Domain.Planning.PlannedMealKind.Recipe,
                PlannedMealType.Leftovers => Domain.Planning.PlannedMealKind.Leftovers,
                PlannedMealType.Custom => Domain.Planning.PlannedMealKind.Custom,
                _ => Domain.Planning.PlannedMealKind.EatingOut,
            },
            request.RecipeId,
            request.Scale?.Numerator,
            request.Scale?.Denominator,
            request.EaterIds,
            request.Note,
            request.LeftoversOf,
            request.SourceScale?.Numerator,
            request.SourceScale?.Denominator,
            request.Title
        );

    public static UpdatePlannedMeal ToCommand(
        this PlannedMealChanges request,
        Domain.Households.Caller caller,
        DateOnly monday,
        Guid mealId
    ) =>
        new(
            caller,
            monday,
            mealId,
            request.Scale?.Numerator,
            request.Scale?.Denominator,
            request.EaterIds,
            request.Note
        );

    private static PlannedMealDetail ToDetail(PlannedMealView view) =>
        new(
            view.Meal.Id,
            view.Meal.Day,
            view.Meal.Position,
            view.Meal.Kind switch
            {
                Domain.Planning.PlannedMealKind.Recipe => PlannedMealType.Recipe,
                Domain.Planning.PlannedMealKind.Leftovers => PlannedMealType.Leftovers,
                Domain.Planning.PlannedMealKind.Custom => PlannedMealType.Custom,
                _ => PlannedMealType.EatingOut,
            },
            view.RecipeGone,
            new Fraction((long)view.Meal.Scale.Numerator, (long)view.Meal.Scale.Denominator),
            view.EaterIds,
            view.Everyone,
            [.. view.FoodConflicts.Select(c => c.ToDetail())],
            view.Outcome switch
            {
                PlannedOutcome.Cooked when view.Entry is { } entry => new PlannedOutcomeDetail(
                    PlannedOutcomeKind.Cooked,
                    entry.Id,
                    entry.CookedOn,
                    [.. entry.Verdicts.Select(v => v.ToDetail())]
                ),
                PlannedOutcome.Skipped => new PlannedOutcomeDetail(PlannedOutcomeKind.Skipped),
                _ => new PlannedOutcomeDetail(PlannedOutcomeKind.None),
            },
            view.Shopped,
            view.RecipeId,
            view.Title,
            view.Meal.Note,
            view.Meal.LeftoversOf,
            view.SourceDay,
            view.LeftoverIds is { Count: > 0 } ? view.LeftoverIds : null,
            view.Photo?.ToDetail(),
            view.ShownMinutes
        );
}
