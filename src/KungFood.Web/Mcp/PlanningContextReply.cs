using System.Text;
using System.Text.RegularExpressions;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static partial class PlanningContextReply
{
    public static CallToolResult From(PlanningContext context)
    {
        var output = BuildOutput(context);
        return McpReply.Success(FormatText(output), output);
    }

    public static PlanningContextOutput BuildOutput(PlanningContext context) =>
        new(
            new PlanningWeekOutput(
                FormatDay(context.Monday),
                FormatDay(context.Monday.AddDays(6)),
                FormatDay(context.Today),
                [.. context.OpenDays.Select(FormatDay)]
            ),
            [
                .. context.Eaters.Select(e => new PlanningEaterOutput(
                    e.Id,
                    e.Name,
                    e.IsMember,
                    [.. e.DietaryFlags.Select(ToKebabCase)],
                    [
                        .. e.FoodExclusions.Select(f => new PlanningEaterFoodOutput(
                            f.FoodId,
                            f.FoodName,
                            f.Kind == FoodExclusionKind.Allergy ? "allergy" : "avoids"
                        )),
                    ]
                )),
            ],
            [
                .. context.Recipes.Select(r => new PlanningRecipeOutput(
                    r.Id,
                    r.Title,
                    FormatDay(r.LastCookedOn),
                    [
                        .. r.Verdicts.Select(v => new PlanningVerdictOutput(
                            v.EaterId,
                            ToKebabCase(v.Verdict),
                            FormatDay(v.CookedOn)
                        )),
                    ],
                    r.RefusedTwiceBy
                )),
            ],
            context.MoreCooked,
            [
                .. context.Pantry.Select(f => new PlanningPantryFoodOutput(
                    f.FoodId,
                    f.Name,
                    f.Low,
                    f.UseBy is { } useBy ? FormatDay(useBy) : null
                )),
            ],
            context.MorePantry,
            [.. context.Tags.Select(t => new PlanningTagOutput(t.Label, t.Count))]
        );

    public static string FormatText(PlanningContextOutput context)
    {
        var names = context.Eaters.ToDictionary(e => e.Id, e => e.Name);
        var text = new StringBuilder();
        text.AppendLine(
            $"Week of {context.Week.Monday} to {context.Week.Sunday}; today is {context.Week.Today}."
        );
        text.AppendLine(
            context.Week.OpenDays.Count > 0
                ? $"Open days (no meal): {string.Join(", ", context.Week.OpenDays)}."
                : "No open days: every day from today on has a meal, or the week is past."
        );

        text.AppendLine("Eaters:");
        foreach (var eater in context.Eaters)
        {
            var line = new StringBuilder(
                $"- {eater.Name} (id {eater.Id}){(eater.Member ? ", member" : "")}"
            );
            if (eater.DietaryFlags.Count > 0)
                line.Append($"; {string.Join(", ", eater.DietaryFlags)}");
            foreach (var food in eater.Foods)
                line.Append(
                    $"; {(food.Kind == "allergy" ? "allergic to" : "avoids")} {food.Name} ({food.FoodId})"
                );
            text.AppendLine(line.ToString());
        }

        text.AppendLine(
            context.Recipes.Count > 0
                ? "Recipes cooked, most recently first:"
                : "No recipe has been cooked yet."
        );
        foreach (var recipe in context.Recipes)
        {
            var line = new StringBuilder(
                $"- {recipe.Title} (id {recipe.Id}); last cooked {recipe.LastCookedOn}"
            );
            if (recipe.Verdicts.Count > 0)
                line.Append(
                    $"; {string.Join(", ", recipe.Verdicts.Select(v => $"{names.GetValueOrDefault(v.EaterId, "?")} {v.Verdict} ({v.CookedOn})"))}"
                );
            if (recipe.RefusedTwiceBy.Count > 0)
                line.Append(
                    $"; REFUSED TWICE BY {string.Join(", ", recipe.RefusedTwiceBy.Select(id => names.GetValueOrDefault(id, "?")))} (never proposed on a night they eat)"
                );
            text.AppendLine(line.ToString());
        }
        if (context.MoreCooked > 0)
            text.AppendLine($"{context.MoreCooked} more cooked recipes are not shown.");

        text.AppendLine(
            context.Pantry.Count > 0
                ? "On hand in the pantry:"
                : "Nothing is on hand in the pantry."
        );
        foreach (var food in context.Pantry)
            text.AppendLine(
                $"- {food.Name} ({food.FoodId}){(food.Low ? ", low" : "")}{(food.UseBy is { } useBy ? $", use by {useBy}" : "")}"
            );
        if (context.MorePantry > 0)
            text.AppendLine($"{context.MorePantry} more foods are not shown.");

        text.AppendLine(
            context.Tags.Count > 0
                ? $"Tags: {string.Join(", ", context.Tags.Select(t => $"{t.Name} ({t.Recipes})"))}."
                : "The household has no recipe tags."
        );
        return text.ToString().TrimEnd();
    }

    private static string FormatDay(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static string ToKebabCase<T>(T value)
        where T : struct, Enum => Capital().Replace(value.ToString(), "-$1").ToLowerInvariant();

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex Capital();
}
