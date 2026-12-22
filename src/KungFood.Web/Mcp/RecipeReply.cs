using System.Text;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class RecipeReply
{
    private const string EstimateNote =
        "~ marks a weight estimated from USDA average weights. It is an estimate, not a measured weight.";

    public static CallToolResult From(ScaledRecipe scaled)
    {
        var output = BuildOutput(scaled);
        return McpReply.Success(FormatText(output), output);
    }

    public static RecipeOutput BuildOutput(ScaledRecipe scaled)
    {
        var recipe = scaled.Recipe;
        return new RecipeOutput(
            recipe.Id,
            recipe.Version,
            recipe.Title,
            scaled.Scale.ToString(),
            scaled.Units.ToString(),
            scaled.YieldText,
            recipe.PrepMinutes,
            recipe.CookMinutes,
            recipe.TotalMinutes,
            [
                .. scaled.IngredientGroups.Select(g => new RecipeIngredientGroupOutput(
                    g.Name,
                    [
                        .. g.Lines.Select(l => new RecipeLineOutput(
                            l.Amount,
                            l.Label,
                            l.Estimate,
                            l.Text
                        )),
                    ]
                )),
            ],
            [
                .. recipe.StepGroups.Select(g => new RecipeStepGroupOutput(
                    g.Name,
                    [.. g.Steps.Select(s => s.Text)]
                )),
            ],
            recipe.Notes,
            recipe.Tags,
            DescribeSource(recipe.Provenance),
            scaled.HasEstimates
        );
    }

    public static string FormatText(RecipeOutput recipe)
    {
        var text = new StringBuilder();
        text.AppendLine($"# {recipe.Title}");
        text.AppendLine($"Version {recipe.Version}.");
        text.AppendLine(
            recipe.Scale == "1"
                ? $"Amounts as written, in {recipe.Units} units."
                : $"Amounts scaled by {recipe.Scale}, in {recipe.Units} units."
        );
        if (recipe.Yield is not null)
            text.AppendLine($"Makes: {recipe.Yield}");
        var times = new[]
        {
            recipe.PrepMinutes is { } prep ? $"prep {prep} min" : null,
            recipe.CookMinutes is { } cook ? $"cook {cook} min" : null,
            recipe.TotalMinutes is { } total ? $"total {total} min" : null,
        }.OfType<string>();
        if (times.Any())
            text.AppendLine($"Time: {string.Join(", ", times)} (not scaled)");
        if (recipe.Tags.Count > 0)
            text.AppendLine($"Tags: {string.Join(", ", recipe.Tags)}");
        if (recipe.Source is not null)
            text.AppendLine($"Source: {recipe.Source}");

        text.AppendLine().AppendLine("## Ingredients");
        foreach (var group in recipe.IngredientGroups)
        {
            if (group.Name is not null)
                text.AppendLine($"### {group.Name}");
            foreach (var line in group.Lines)
                text.AppendLine(
                    $"- {(line.Amount.Length > 0 ? $"{line.Amount} " : "")}{line.Item}"
                );
        }
        if (recipe.HasEstimatedWeights)
            text.AppendLine().AppendLine(EstimateNote);

        text.AppendLine().AppendLine("## Steps");
        foreach (var group in recipe.StepGroups)
        {
            if (group.Name is not null)
                text.AppendLine($"### {group.Name}");
            foreach (var (step, number) in group.Steps.Select((s, i) => (s, i + 1)))
                text.AppendLine($"{number}. {step}");
        }

        if (recipe.Notes.Count > 0)
        {
            text.AppendLine().AppendLine("## Notes");
            foreach (var note in recipe.Notes)
                text.AppendLine($"- {note}");
        }
        return text.ToString().TrimEnd();
    }

    private static string? DescribeSource(RecipeProvenance? provenance) =>
        provenance switch
        {
            null => null,
            { Method: ExtractionSource.AssistantSaved } assistant =>
                $"saved by an assistant through the access token {assistant.AssistantTokenName}"
                    + (assistant.SourceUrl is { } from ? $", from {from.AbsoluteUri}" : ""),
            { SourceUrl: { } url } => url.AbsoluteUri,
            { FileName: { } name } => $"imported from the file {name}",
            _ => "imported from pasted text",
        };
}
