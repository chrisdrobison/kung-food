using System.Globalization;
using System.Text;
using KungFood.Application.Planning;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class WeekPlanUpdateReply
{
    public static CallToolResult ReplyWithUpdate(WeekPlanUpdate update, DateOnly today)
    {
        var meals = DescribeMeals(update, today);
        var output = new WeekPlanUpdateOutput(
            meals.Any(m => m.Result != "unchanged"),
            !update.Applied,
            meals,
            [
                .. update.WouldRemove.Select(m => new MealToRemoveOutput(
                    m.Id,
                    FindTitle(update.Before, m.Id),
                    m.Day.ToString("yyyy-MM-dd")
                )),
            ],
            [],
            WeekPlanReply.BuildOutput(update.Week)
        );
        return McpReply.Success(FormatText(output), output);
    }

    public static CallToolResult ReplyWithRefusals(IReadOnlyList<RefusedMealChangeOutput> refused)
    {
        var text = new StringBuilder("Nothing was changed: a call is all or nothing.\n");
        foreach (var meal in refused)
            text.AppendLine(
                meal.MealId is null ? $"  {meal.Reason}" : $"  meal id {meal.MealId}: {meal.Reason}"
            );
        text.Append("Fix what is named above and send the whole call again.");
        return McpReply.Success(
            text.ToString(),
            new WeekPlanUpdateOutput(false, false, [], [], refused, null)
        );
    }

    public static RefusedMealChangeOutput DescribeRefusedMeal(
        PlannedMealChangeRefusal refusal,
        DateOnly monday
    ) =>
        new(
            refusal.MealId.ToString(),
            refusal.Error switch
            {
                NoSuchPlannedMeal =>
                    "the week has no meal with that id; use the ids get_week_plan gives for a date in that week.",
                PlannedMealNamedTwice => "it is named twice in changes; give each meal one entry.",
                PlannedMealAlsoRemoved =>
                    "it is removed in this call, by itself or with the meal it is leftovers of; leave it out of changes.",
                PlannedMealChangeEmpty =>
                    "the entry names nothing to change: give day, scale, eaterIds or note.",
                PlannedMealNotRecipeMeal =>
                    "only a recipe meal has a scale; this one is leftovers, eating out or custom.",
                PlannedPlaceInvalid =>
                    $"the day is not in the week starting {monday:yyyy-MM-dd} (Monday to Sunday); to move a meal to another week, add it there with commit_week_plan and remove it here.",
                PlannedMealScaleInvalid =>
                    "the scale must be an exact fraction or decimal above 0, such as 1/2, 2 or 1.5.",
                PlannedMealNoteTooLong note => $"the note is longer than {note.Limit} characters.",
                PlannedMealEatersInvalid eaters => eaters.Problem switch
                {
                    PlannedMealEatersProblem.Empty =>
                        "eaterIds is empty; name every eater for everyone, or leave it out to keep who eats.",
                    PlannedMealEatersProblem.Unknown =>
                        "an eater id is not in this household; use the ids get_week_plan gives.",
                    _ => "an eater id is named twice.",
                },
                PickHasAllergyConflict conflict => string.Join(
                    "; ",
                    conflict
                        .Meal.Faults.Where(f => f.Blocking)
                        .Select(f => PlanCheckReply.Describe(f.Fault))
                ) + $" ({conflict.Meal.Title}); leave them off that meal.",
                PlanDayFull full =>
                    $"that day would hold more than the most meals it may ({full.Limit}).",
                LeftoversBeforeSource { SourceMoved: true } =>
                    "this would put the meal after leftovers of it; move them too, in the same call.",
                LeftoversBeforeSource => "leftovers must come after the meal they are of.",
                _ => "it cannot be changed.",
            }
        );

    /// <summary>Each meal's result in words, with what to do about the shopping list said once for each recipe.</summary>
    private static IReadOnlyList<UpdatedMealOutput> DescribeMeals(
        WeekPlanUpdate update,
        DateOnly today
    )
    {
        List<UpdatedMealOutput> meals = [];
        HashSet<Guid> advised = [];
        foreach (var outcome in update.Meals)
        {
            var (before, after) = outcome;
            var message =
                after is null ? $"Removed from {FormatDay(before.Day)}."
                : outcome.IsUnchanged ? "It already is as asked; nothing changed."
                : DescribeChanges(before, after, update.Week);
            if (outcome.IsShoppingListOutOfStep)
            {
                message += " It was put on the shopping list, which was not changed";
                message += advised.Add(before.RecipeId!.Value)
                    ? $": {AdviseOnTheList(update.Week.Monday, today, update.StillToCook[before.RecipeId!.Value])}."
                    : ".";
            }
            meals.Add(
                new UpdatedMealOutput(
                    before.Id,
                    FindTitle(update.Before, before.Id),
                    after is null ? "removed"
                        : outcome.IsUnchanged ? "unchanged"
                        : "changed",
                    message,
                    outcome.IsShoppingListOutOfStep
                )
            );
        }
        return meals;
    }

    /// <summary>
    /// Says to look at the list and ask, and what putting the recipe on again would do; the reply knows the plan and not the list.
    /// </summary>
    private static string AdviseOnTheList(
        DateOnly monday,
        DateOnly today,
        IReadOnlyList<Guid> stillToCook
    ) =>
        "read it with get_shopping_list and ask the person before changing it. "
        + (
            stillToCook.Count == 0
                ? $"add_week_to_shopping_list has no meal of the recipe in that week to add again from {FormatDay(today)} on, so its items may no longer be needed; an item can also hold amounts for another recipe or typed by hand"
                : $"add_week_to_shopping_list with date {monday:yyyy-MM-dd} and mealIds {string.Join(", ", stillToCook)} sets the recipe's amounts to its meals in that week still to cook from {FormatDay(today)} on, and puts back what was already bought"
        );

    private static string DescribeChanges(PlannedMeal before, PlannedMeal after, WeekPlanView week)
    {
        List<string> parts = [];
        if (after.Day != before.Day)
            parts.Add($"moved from {FormatDay(before.Day)} to {FormatDay(after.Day)}");
        if (after.Scale != before.Scale)
            parts.Add($"scale {before.Scale} to {after.Scale}");
        if (!after.EaterIds.SequenceEqual(before.EaterIds))
            parts.Add(DescribeEaters(after, week));
        if (after.Note != before.Note)
            parts.Add(after.Note is null ? "note removed" : $"note now \"{after.Note}\"");
        var text = string.Join("; ", parts) + ".";
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static string DescribeEaters(PlannedMeal meal, WeekPlanView week)
    {
        var eating = week.Eaters.Where(e => meal.EaterIds.Contains(e.Id)).ToList();
        return eating.Count == week.Eaters.Count
            ? "for everyone"
            : $"for {string.Join(", ", eating.Select(e => e.Name))}";
    }

    private static string FindTitle(WeekPlanView week, Guid mealId)
    {
        var view = week.Meals.First(m => m.Meal.Id == mealId);
        return view.Meal.Kind switch
        {
            PlannedMealKind.EatingOut => "Eating out",
            PlannedMealKind.Leftovers => view.Title is null
                ? "Leftovers"
                : $"Leftovers of {view.Title}",
            _ => view.Title ?? "?",
        };
    }

    private static string FormatDay(DateOnly day) =>
        day.ToString("dddd yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatText(WeekPlanUpdateOutput update)
    {
        var text = new StringBuilder();
        if (update.NeedsConfirmation)
        {
            text.AppendLine(
                "Nothing was changed: this call removes meals, and removing needs confirmation."
            );
            text.AppendLine("It would remove:");
            foreach (var meal in update.WouldRemove)
                text.AppendLine(
                    $"  {meal.Title} on {FormatDay(DateOnly.ParseExact(meal.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture))} [meal id {meal.MealId}]"
                );
            text.AppendLine(
                "Ask the person whether to remove these. If they agree, send the same call again with confirm true; every entry is then applied."
            );
        }
        else
        {
            text.AppendLine(
                update.Changed
                    ? "Changed the week in one change:"
                    : "Nothing was changed: every meal already is as asked."
            );
            foreach (var meal in update.Meals)
                text.AppendLine($"  {meal.Title}: {meal.Message} [meal id {meal.MealId}]");
        }
        text.AppendLine();
        text.Append(WeekPlanReply.FormatText(update.Week!));
        return text.ToString().TrimEnd();
    }
}
