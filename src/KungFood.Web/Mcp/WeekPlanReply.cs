using System.Globalization;
using System.Text;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class WeekPlanReply
{
    public static CallToolResult From(WeekPlanView plan)
    {
        var output = BuildOutput(plan);
        return McpReply.Success(FormatText(output), output);
    }

    public static WeekPlanOutput BuildOutput(WeekPlanView plan)
    {
        var names = plan.Eaters.ToDictionary(e => e.Id, e => e.Name);
        var days = Enumerable
            .Range(0, 7)
            .Select(offset => plan.Monday.AddDays(offset))
            .Select(day => new PlanDayOutput(
                day.ToString("yyyy-MM-dd"),
                day.DayOfWeek.ToString(),
                [
                    .. plan
                        .Meals.Where(m => m.Meal.Day == day)
                        .OrderBy(m => m.Meal.Position)
                        .Select(m => ToMealOutput(m, names)),
                ]
            ))
            .ToList();
        return new WeekPlanOutput(
            plan.Monday.ToString("yyyy-MM-dd"),
            [.. plan.Eaters.Select(e => e.Name)],
            [.. plan.Eaters.Select(e => new EaterRefOutput(e.Id, e.Name))],
            days
        );
    }

    private static PlanMealOutput ToMealOutput(
        PlannedMealView view,
        Dictionary<Guid, string> names
    ) =>
        new(
            view.Meal.Id,
            view.Meal.Kind switch
            {
                PlannedMealKind.Recipe => "recipe",
                PlannedMealKind.Leftovers => "leftovers",
                PlannedMealKind.Custom => "custom",
                _ => "eating-out",
            },
            view.Title,
            view.RecipeId,
            view.Meal.Scale.ToString(),
            [.. view.EaterIds.Select(id => names.GetValueOrDefault(id, "?"))],
            view.Everyone,
            view.Meal.Note,
            view.Outcome switch
            {
                PlannedOutcome.Cooked => "cooked",
                PlannedOutcome.Skipped => "not-cooked",
                _ => "none",
            },
            [
                .. (view.Entry?.Verdicts ?? []).Select(v =>
                    $"{v.EaterName}: {v.Verdict.ToString().ToLowerInvariant()}"
                ),
            ],
            [
                .. view.FoodConflicts.Select(c =>
                    $"{c.EaterName}: {c.FoodName} ({(c.Kind == Domain.Eaters.FoodExclusionKind.Allergy ? "allergy" : "avoided")})"
                ),
            ],
            view.RecipeGone,
            view.Shopped
        );

    public static string FormatText(WeekPlanOutput plan)
    {
        var text = new StringBuilder();
        text.AppendLine(
            $"Week of {plan.Week} (Monday to Sunday). Eaters: {string.Join(", ", plan.Eaters)}."
        );
        text.AppendLine(
            $"Eater ids: {string.Join("; ", plan.EaterRefs.Select(e => $"{e.Name} = {e.Id}"))}."
        );
        foreach (var day in plan.Days)
        {
            text.AppendLine($"{day.Weekday} {day.Date}:");
            if (day.Meals.Count == 0)
                text.AppendLine("  nothing planned");
            foreach (var meal in day.Meals)
                text.AppendLine($"  - {FormatMealLine(meal)}");
        }
        if (plan.Days.All(d => d.Meals.Count == 0))
            text.AppendLine("Nothing is planned this week.");
        return text.ToString().TrimEnd();
    }

    private static string FormatMealLine(PlanMealOutput meal)
    {
        var line = new StringBuilder(
            meal.Kind switch
            {
                "eating-out" => "Eating out",
                "leftovers" => meal.Title is null ? "Leftovers" : $"Leftovers: {meal.Title}",
                _ => $"{meal.Title}{(meal.RecipeId is { } id ? $" (id {id})" : "")}",
            }
        );
        if (meal.RecipeDeleted)
            line.Append(" [recipe deleted]");
        if (meal.Kind == "recipe" && meal.Scale != "1")
            line.Append($"; scale {meal.Scale}");
        line.Append(
            meal.Everyone ? "; for everyone"
            : meal.Eaters.Count > 0 ? $"; for {string.Join(", ", meal.Eaters)}"
            : "; for nobody"
        );
        if (meal.Note is not null)
            line.Append($"; note: {meal.Note}");
        if (meal.Outcome == "cooked")
            line.Append(
                meal.Verdicts.Count > 0
                    ? $"; cooked ({string.Join(", ", meal.Verdicts)})"
                    : "; cooked"
            );
        else if (meal.Outcome == "not-cooked")
            line.Append("; not cooked");
        if (meal.FoodConflicts.Count > 0)
            line.Append($"; FOOD CONFLICTS: {string.Join(", ", meal.FoodConflicts)}");
        if (meal.PutOnShoppingList)
            line.Append("; put on the shopping list");
        line.Append($" [meal id {meal.Id}]");
        return line.ToString();
    }
}
