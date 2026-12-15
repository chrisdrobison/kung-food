using System.Text;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class WeekProposalReply
{
    private const string Limits =
        "Only the ingredient lines the catalogue recognises are checked against what each eater does not eat, so a pick is not promised safe.";

    public static CallToolResult From(DateOnly monday, WeekProposal proposal)
    {
        var output = new WeekProposalOutput(
            monday.ToString("yyyy-MM-dd"),
            [
                .. proposal.Days.Select(d => new ProposedDayOutput(
                    d.Day.ToString("yyyy-MM-dd"),
                    d.Day.DayOfWeek.ToString(),
                    d.Pick is null ? null : Recipe(d.Pick),
                    [.. d.Alternates.Select(Recipe)],
                    [.. d.Eaters.Select(e => new EaterRefOutput(e.Id, e.Name))],
                    d.BudgetMinutes,
                    d.Locked,
                    d.Scale,
                    d.Leftovers is { } of
                        ? new ProposedLeftoversOutput(
                            of.SourceDay.ToString("yyyy-MM-dd"),
                            of.RecipeId,
                            of.Title
                        )
                        : null
                )),
            ],
            proposal.LeftOut,
            [.. (proposal.Preferences ?? []).Select(Preference)],
            Limits
        );
        return McpReply.Success(Text(output), output);
    }

    private static PreferenceOutput Preference(PreferenceOutcome outcome)
    {
        var p = outcome.Preference;
        var kind = p.Meal is { } meal
            ? meal.Type switch
            {
                MealKindType.Tag => meal.Tag!,
                MealKindType.Group => meal.Group!.Value.ToString(),
                _ => "Meatless",
            }
            : "";
        var (name, summary, found) = p.Kind switch
        {
            PreferenceKind.Nights => (
                "nights",
                p.Max is { } max
                    ? $"{kind}: {p.Min} to {max} {(max == 1 ? "meal" : "meals")}"
                    : $"{kind}: at least {p.Min} {(p.Min == 1 ? "meal" : "meals")}",
                outcome.Found
            ),
            PreferenceKind.Day => ("day", $"{kind} on {p.Day:yyyy-MM-dd}", null),
            PreferenceKind.UseFood => ("use-food", $"Use {p.FoodName?.ToLowerInvariant()}", null),
            _ => ("avoid-food", $"No {p.FoodName?.ToLowerInvariant()}", null),
        };
        return new(name, summary, outcome.Met, found);
    }

    private static ProposedRecipeOutput Recipe(ProposedRecipe recipe) =>
        new(recipe.RecipeId, recipe.Title, recipe.Reasons);

    private static string Text(WeekProposalOutput proposal)
    {
        var text = new StringBuilder();
        text.AppendLine($"Proposal for the week of {proposal.Week}; nothing has been planned.");
        if (proposal.Days.Count == 0)
            text.AppendLine("There is no empty day left in this week to propose for.");
        foreach (var day in proposal.Days)
        {
            text.AppendLine(
                $"{day.Weekday} {day.Date} (for {string.Join(", ", day.Eaters.Select(e => $"{e.Name} {e.Id}"))}"
                    + (day.BudgetMinutes is { } budget ? $"; up to {budget} minutes" : "")
                    + "):"
            );
            if (day.Leftovers is { } of)
                text.AppendLine(
                    $"  leftovers of {of.Title} (id {of.Id}) from {of.SourceDate}: add as an entry with leftovers true"
                );
            else
                text.AppendLine(
                    day.Pick is null
                        ? "  no recipe left to propose"
                        : $"  {(day.Locked ? "kept" : "pick")}: {Line(day.Pick)}"
                            + (
                                day.Scale > 1
                                    ? $" - cook at scale {day.Scale} to cover leftovers"
                                    : ""
                            )
                );
            foreach (var other in day.Alternates)
                text.AppendLine($"  alternate: {Line(other)}");
        }
        foreach (var p in proposal.Preferences)
            text.AppendLine($"Preference {(p.Met ? "met" : "not met")}: {p.Summary}");
        if (proposal.LeftOut > 0)
            text.AppendLine(
                proposal.LeftOut == 1
                    ? "1 recipe was left out because someone does not eat an ingredient."
                    : $"{proposal.LeftOut} recipes were left out because someone does not eat an ingredient."
            );
        text.Append(proposal.Limits);
        return text.ToString();
    }

    private static string Line(ProposedRecipeOutput recipe) =>
        $"{recipe.Title} (id {recipe.Id})"
        + (recipe.Reasons.Count > 0 ? $": {string.Join("; ", recipe.Reasons)}" : "");
}
