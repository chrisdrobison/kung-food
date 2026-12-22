using System.Text;
using KungFood.Application.Recipes;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class SavedRecipeReply
{
    public static CallToolResult From(AssistantRecipeSaved saved)
    {
        var recipe = RecipeReply.BuildOutput(saved.Recipe);
        var unsure = saved
            .UnsureLines.Select(l => new UnsureLineOutput(l.GroupName, l.GroupNumber, l.Text))
            .ToList();
        var resembles = saved.Resembles is { } alike
            ? new SimilarRecipeOutput(alike.RecipeId, alike.Title, alike.Reason.ToString())
            : null;
        var action = saved.Made ? "made" : "changed";
        var next =
            unsure.Count > 0
                ? "Tell the member to check these ingredient lines in the app: the parser could not read an amount, unit and food from them, so they were saved as written."
                : null;

        var text = new StringBuilder();
        text.AppendLine(
            saved.Made
                ? $"Made the recipe \"{recipe.Title}\" (id {recipe.Id}), version {recipe.Version}."
                : $"Changed the recipe \"{recipe.Title}\" (id {recipe.Id}); it is now version {recipe.Version}. The earlier version is kept in its history."
        );
        if (resembles is not null)
            text.AppendLine(
                $"It looks like a recipe the household already has: \"{resembles.Title}\" (id {resembles.Id}). The new recipe was saved anyway; tell the member in case they want only one."
            );
        if (next is not null)
        {
            text.AppendLine(next);
            foreach (var line in unsure)
                text.AppendLine(
                    $"  - {(line.Group is null ? $"group {line.GroupNumber}" : $"group {line.GroupNumber} \"{line.Group}\"")}: {line.Text}"
                );
        }
        text.AppendLine().Append(RecipeReply.FormatText(recipe));
        return McpReply.Success(
            text.ToString(),
            new SavedRecipeOutput(
                recipe.Id,
                recipe.Version,
                action,
                recipe,
                unsure,
                resembles,
                next
            )
        );
    }
}
