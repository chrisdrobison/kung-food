using System.Text;
using KungFood.Domain.Imports;
using KungFood.Web.Mapping;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class ImportedRecipeReply
{
    public static CallToolResult From(Import import, string origin)
    {
        var reviewUrl = $"{origin}/recipes/import/{import.Id}";
        var output = import.Status switch
        {
            ImportStatus.Drafted when import.Draft is { } draft => CreateDraftedOutput(
                import.Id,
                reviewUrl,
                draft
            ),
            ImportStatus.NeedsChoice => CreateBareOutput(
                import,
                "needsChoice",
                reviewUrl,
                $"The text holds several recipes. Tell the member to choose which to import in the app at {reviewUrl}."
            ) with
            {
                Found = [.. (import.Found ?? []).Select(f => f.Title)],
            },
            ImportStatus.Failed => CreateBareOutput(
                import,
                "failed",
                reviewUrl,
                $"Tell the member the import failed and why; they can open it in the app at {reviewUrl}."
            ) with
            {
                Failure = (import.Failure ?? ImportFailure.NothingReadable).DescribeFailure(
                    import.Kind
                ),
            },
            ImportStatus.Queued or ImportStatus.Fetched => CreateBareOutput(
                import,
                "reading",
                reviewUrl,
                $"Kung Food is still reading it. Tell the member it will appear in the app's imports at {reviewUrl}."
            ),
            ImportStatus.Saved => CreateBareOutput(
                import,
                "saved",
                reviewUrl,
                $"The member has already saved this import as a recipe; it is at {reviewUrl}."
            ),
            _ => CreateBareOutput(
                import,
                "discarded",
                reviewUrl,
                $"The member has already dealt with this import in the app; it is at {reviewUrl}."
            ),
        };
        return McpReply.Success(FormatText(output), output);
    }

    private static ImportedRecipeOutput CreateBareOutput(
        Import import,
        string state,
        string reviewUrl,
        string next
    ) =>
        new(
            import.Id,
            state,
            reviewUrl,
            next,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

    private static ImportedRecipeOutput CreateDraftedOutput(
        Guid id,
        string reviewUrl,
        ImportDraft draft
    ) =>
        new(
            id,
            "drafted",
            reviewUrl,
            $"Tell the member the draft is ready to review and save in the app at {reviewUrl}; nothing is saved until they do.",
            draft.Title,
            draft.Yield,
            [
                .. draft.IngredientGroups.Select(g => new ImportIngredientGroupOutput(
                    g.Name,
                    [.. g.Lines.Select(l => l.Text)]
                )),
            ],
            [.. draft.StepGroups.Select(g => new ImportStepGroupOutput(g.Name, g.Steps))],
            [
                .. draft
                    .IngredientGroups.Select((g, i) => (Group: g, Number: i + 1))
                    .SelectMany(x =>
                        x.Group.Lines.Where(l => l.Unsure)
                            .Select(l => new UnsureLineOutput(x.Group.Name, x.Number, l.Text))
                    ),
            ],
            draft.HasAiMarks,
            draft.Duplicates.FirstOrDefault() is { } alike
                ? new SimilarRecipeOutput(alike.RecipeId, alike.Title, alike.Reason.ToString())
                : null,
            null,
            null
        );

    private static string FormatText(ImportedRecipeOutput o)
    {
        var text = new StringBuilder();
        text.AppendLine($"Import {o.ImportId}: {o.State}. Review it at {o.ReviewUrl}");
        text.AppendLine(o.Next);
        if (o.Title is not null)
            text.AppendLine().AppendLine($"# {o.Title}");
        if (o.Yield is not null)
            text.AppendLine($"Yield: {o.Yield}");
        foreach (var group in o.IngredientGroups ?? [])
        {
            text.AppendLine().AppendLine(group.Name ?? "Ingredients");
            foreach (var line in group.Lines)
                text.AppendLine($"- {line}");
        }
        foreach (var group in o.StepGroups ?? [])
        {
            text.AppendLine().AppendLine(group.Name ?? "Steps");
            for (var i = 0; i < group.Steps.Count; i++)
                text.AppendLine($"{i + 1}. {group.Steps[i]}");
        }
        if (o.UnsureLines is { Count: > 0 })
        {
            text.AppendLine().AppendLine("The parser could not read these ingredient lines:");
            foreach (var line in o.UnsureLines)
                text.AppendLine($"  - group {line.GroupNumber}: {line.Text}");
        }
        if (o.ModelFilled == true)
            text.AppendLine()
                .AppendLine(
                    "A model filled part of this draft; the member should check it in the app."
                );
        if (o.Resembles is { } alike)
            text.AppendLine()
                .AppendLine(
                    $"It looks like a recipe the household already has: \"{alike.Title}\" (id {alike.Id})."
                );
        if (o.Found is { Count: > 0 })
        {
            text.AppendLine().AppendLine("Recipes found:");
            foreach (var title in o.Found)
                text.AppendLine($"- {title}");
        }
        if (o.Failure is not null)
            text.AppendLine().AppendLine(o.Failure);
        return text.ToString();
    }
}
