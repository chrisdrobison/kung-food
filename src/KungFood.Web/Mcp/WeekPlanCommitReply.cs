using System.Text;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class WeekPlanCommitReply
{
    public static CallToolResult Added(IReadOnlyList<ProposalPick> picks, WeekPlanView week)
    {
        var added = picks
            .Select(
                (p, i) =>
                    new AddedMealOutput(
                        i + 1,
                        p.Day.ToString("yyyy-MM-dd"),
                        p.RecipeId,
                        (p.Leftovers ? "Leftovers of " : "")
                            + (
                                week.Meals.FirstOrDefault(m => m.Meal.RecipeId == p.RecipeId)?.Title
                                ?? "?"
                            )
                    )
            )
            .ToList();
        var plan = WeekPlanReply.Output(week);
        var text = new StringBuilder();
        text.AppendLine($"Added {added.Count} meal(s) in one change:");
        foreach (var meal in added)
            text.AppendLine($"  {meal.Entry}. {meal.Title} on {meal.Day}");
        text.AppendLine();
        text.Append(WeekPlanReply.Text(plan));
        return McpReply.Success(text.ToString(), new WeekPlanCommitOutput(true, added, [], plan));
    }

    public static CallToolResult Refused(IReadOnlyList<RefusedMealOutput> refused)
    {
        var text = new StringBuilder("Nothing was added: a meal plan change is all or nothing.\n");
        foreach (var entry in refused)
            text.AppendLine($"  entry {entry.Entry}: {entry.Reason}");
        text.Append("Fix the entries named and send the whole call again.");
        return McpReply.Success(
            text.ToString(),
            new WeekPlanCommitOutput(false, [], refused, null)
        );
    }

    public static RefusedMealOutput Refusal(
        ProposalPickRefusal refusal,
        DateOnly monday,
        string? day,
        string? recipeId
    ) =>
        new(
            refusal.Index + 1,
            day,
            recipeId,
            refusal.Error switch
            {
                NoSuchRecipe => "there is no recipe with that id in this household.",
                PlannedPlaceInvalid =>
                    $"the day is not in the week starting {monday:yyyy-MM-dd} (Monday to Sunday).",
                PlannedMealScaleInvalid =>
                    "the scale must be an exact fraction or decimal above 0, such as 1/2, 2 or 1.5.",
                PlannedMealNoteTooLong note => $"the note is longer than {note.Limit} characters.",
                PlannedMealEatersInvalid eaters => eaters.Problem switch
                {
                    PlannedMealEatersProblem.Empty =>
                        "eaterIds is empty; leave it out for everyone in the household.",
                    PlannedMealEatersProblem.Unknown =>
                        "an eater id is not in this household; use the ids get_week_plan gives.",
                    _ => "an eater id is named twice.",
                },
                PickHasAllergyConflict conflict => string.Join(
                    "; ",
                    conflict
                        .Meal.Faults.Where(f => f.Blocking)
                        .Select(f => PlanCheckReply.Describe(f.Fault))
                )
                    + $" ({conflict.Meal.Title}); change who eats it or choose another recipe. Only ingredient lines the catalogue recognises are checked.",
                NoSuchPlannedMeal =>
                    "leftovers are of a recipe meal the week holds, and it holds none of that recipe; add the meal in the same call or an earlier one.",
                LeftoversBeforeSource =>
                    "leftovers must come on a later day than the meal they are of, or the same day.",
                PlanDayFull full => $"that day already holds the most meals it may ({full.Limit}).",
                _ => "it cannot be added.",
            }
        );
}
