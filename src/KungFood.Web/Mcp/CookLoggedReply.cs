using System.Text;
using KungFood.Domain.CookLog;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class CookLoggedReply
{
    public static CallToolResult From(CookLogEntry entry)
    {
        var output = new CookLoggedOutput(
            entry.Id,
            entry.RecipeId,
            entry.CookedOn.ToString("yyyy-MM-dd"),
            entry.Scale.ToString(),
            entry.Note,
            [
                .. entry.Verdicts.Select(v => new CookLoggedVerdictOutput(
                    v.EaterId,
                    v.EaterName,
                    v.Verdict.ToString(),
                    v.Note
                )),
            ]
        );
        var text = new StringBuilder(
            $"Logged recipe {output.RecipeId} as cooked on {output.CookedOn} at scale {output.Scale} (entry {output.Id})."
        );
        if (output.Note is not null)
            text.Append($" Note: {output.Note}");
        foreach (var verdict in output.Verdicts)
            text.Append($"\n  {verdict.Eater}: {verdict.Verdict.ToLowerInvariant()}");
        return McpReply.Success(text.ToString(), output);
    }
}
