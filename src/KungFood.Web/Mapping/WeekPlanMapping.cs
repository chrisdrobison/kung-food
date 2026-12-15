using KungFood.Application.Planning;
using KungFood.Contracts;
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
            view.AddedToShoppingAt,
            view.HouseholdAvoidsFoods
        );

    public static WeekAddedToShoppingListDetail ToDetail(this WeekAddedToShoppingList added) =>
        new(
            added.RecipesAdded,
            added.ReplacedRecipeIds,
            added.ShoppingListVersion,
            added.Week.ToDetail()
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
            proposal.LeftOut
        );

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
                _ => Domain.Planning.PlannedMealKind.EatingOut,
            },
            request.RecipeId,
            request.Scale?.Numerator,
            request.Scale?.Denominator,
            request.EaterIds,
            request.Note,
            request.LeftoversOf,
            request.SourceScale?.Numerator,
            request.SourceScale?.Denominator
        );

    public static ChangePlannedMeal ToCommand(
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
            view.RecipeId,
            view.Title,
            view.Meal.Note,
            view.Meal.LeftoversOf,
            view.SourceDay,
            view.LeftoverIds is { Count: > 0 } ? view.LeftoverIds : null
        );
}
