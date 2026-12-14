using System.Text;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class PlanCheckReply
{
    private const string Limits =
        "Only the ingredient lines the catalogue recognises are checked against what each eater does not eat, so a plan with no fault is not promised safe.";

    public static CallToolResult From(IReadOnlyList<CheckedMeal> meals)
    {
        var output = new PlanCheckOutput(
            meals.Any(m => m.Blocked),
            [
                .. meals.Select(m => new CheckedMealOutput(
                    m.Index + 1,
                    m.Meal.Day.ToString("yyyy-MM-dd"),
                    m.Meal.RecipeId,
                    m.Title,
                    [.. m.Faults.Select(Fault)]
                )),
            ],
            Limits
        );
        return McpReply.Success(Text(output), output);
    }

    public static string Describe(NightFault fault) =>
        fault.Kind switch
        {
            NightFaultKind.Allergy => $"{fault.EaterName} is allergic to {fault.FoodName}",
            NightFaultKind.Avoided => $"{fault.EaterName} avoids {fault.FoodName}",
            NightFaultKind.OverTime =>
                $"it takes {fault.Minutes} minutes, over the {fault.BudgetMinutes} minute limit of that day",
            _ => $"{fault.EaterName} refused it at their last two verdicts",
        };

    private static PlanFaultOutput Fault(PlanFault found) =>
        new(
            found.Fault.Kind switch
            {
                NightFaultKind.Allergy => "allergy",
                NightFaultKind.Avoided => "avoided",
                NightFaultKind.OverTime => "over-time",
                _ => "refused-twice",
            },
            found.Blocking,
            found.Fault.EaterId,
            found.Fault.EaterName,
            found.Fault.FoodName,
            found.Fault.Minutes,
            found.Fault.BudgetMinutes,
            Describe(found.Fault)
        );

    private static string Text(PlanCheckOutput check)
    {
        var text = new StringBuilder("Nothing was saved. ");
        text.AppendLine(
            check.WouldBeRefused
                ? "commit_week_plan would refuse this plan: a meal has an allergy conflict."
            : check.Meals.Any(m => m.Faults.Count > 0)
                ? "commit_week_plan would accept this plan; the warnings are for the person to weigh."
            : "No fault was found in the ingredient lines the catalogue recognises."
        );
        foreach (var meal in check.Meals)
        {
            text.AppendLine($"  {meal.Entry}. {meal.Title} on {meal.Day}");
            foreach (var fault in meal.Faults)
                text.AppendLine(
                    $"     {(fault.Blocking ? "blocking" : "warning")}: {fault.Message}"
                );
        }
        text.Append(check.Limits);
        return text.ToString();
    }
}
