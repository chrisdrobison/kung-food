namespace KungFood.Domain.Recipes;

/// <summary>
/// What changed between two states of a recipe. Groups, lines and steps are matched by id, so a rename or a move is
/// not a removal and an addition. Quantities are only compared for equality.
/// </summary>
public static class RecipeDiff
{
    public static IReadOnlyList<RecipeChange> Compare(Recipe from, Recipe to)
    {
        var changes = new List<RecipeChange>();
        if (!string.Equals(from.Title, to.Title, StringComparison.Ordinal))
            changes.Add(new TitleChanged(from.Title, to.Title));

        if (from.Yield != to.Yield)
            changes.Add(new YieldChanged(from.Yield, to.Yield));
        if (from.PrepMinutes != to.PrepMinutes)
            changes.Add(new TimeChanged(RecipeTime.Prep, from.PrepMinutes, to.PrepMinutes));
        if (from.CookMinutes != to.CookMinutes)
            changes.Add(new TimeChanged(RecipeTime.Cook, from.CookMinutes, to.CookMinutes));
        if (from.TotalMinutes != to.TotalMinutes)
            changes.Add(new TimeChanged(RecipeTime.Total, from.TotalMinutes, to.TotalMinutes));

        AddIngredientChanges(from, to, changes);
        AddStepChanges(from, to, changes);
        AddNoteChanges(from.Notes, to.Notes, changes);
        changes.AddRange(to.Tags.Except(from.Tags).Select(t => new TagAdded(t)));
        changes.AddRange(from.Tags.Except(to.Tags).Select(t => new TagRemoved(t)));
        return changes;
    }

    /// <summary>Adds note changes, matching identical text first and pairing the rest in order.</summary>
    private static void AddNoteChanges(
        IReadOnlyList<string> from,
        IReadOnlyList<string> to,
        List<RecipeChange> changes
    )
    {
        var gone = from.ToList();
        var fresh = new List<string>();
        foreach (var note in to)
            if (!gone.Remove(note))
                fresh.Add(note);

        var edits = Math.Min(gone.Count, fresh.Count);
        for (var i = 0; i < edits; i++)
            changes.Add(new NoteChanged(gone[i], fresh[i]));
        changes.AddRange(fresh.Skip(edits).Select(n => new NoteAdded(n)));
        changes.AddRange(gone.Skip(edits).Select(n => new NoteRemoved(n)));

        if (gone.Count == 0 && fresh.Count == 0 && !from.SequenceEqual(to))
            changes.Add(new RecipePartsReordered(RecipePart.Notes, null, null));
    }

    private static void AddIngredientChanges(Recipe from, Recipe to, List<RecipeChange> changes)
    {
        var oldGroups = from.IngredientGroups.ToDictionary(g => g.Id);
        var newGroups = to.IngredientGroups.ToDictionary(g => g.Id);
        var oldLines = from
            .IngredientGroups.SelectMany(g => g.Lines.Select(l => (Line: l, Group: g)))
            .ToDictionary(x => x.Line.Id);
        var newLineIds = to.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id).ToHashSet();

        foreach (var group in to.IngredientGroups)
        {
            if (!oldGroups.TryGetValue(group.Id, out var before))
                changes.Add(new IngredientGroupAdded(group.Id, group.Name));
            else if (!string.Equals(before.Name, group.Name, StringComparison.Ordinal))
                changes.Add(new IngredientGroupRenamed(group.Id, before.Name, group.Name));
        }
        changes.AddRange(
            from.IngredientGroups.Where(g => !newGroups.ContainsKey(g.Id))
                .Select(g => new IngredientGroupRemoved(g.Id, g.Name))
        );
        if (
            IsReordered(
                from.IngredientGroups.Select(g => g.Id),
                to.IngredientGroups.Select(g => g.Id)
            )
        )
            changes.Add(new RecipePartsReordered(RecipePart.IngredientGroups, null, null));

        foreach (var group in to.IngredientGroups)
        foreach (var line in group.Lines)
        {
            if (!oldLines.TryGetValue(line.Id, out var before))
            {
                changes.Add(new IngredientLineAdded(line, group.Id, group.Name));
                continue;
            }
            if (before.Group.Id != group.Id)
                changes.Add(
                    new IngredientLineMoved(
                        line,
                        before.Group.Id,
                        before.Group.Name,
                        group.Id,
                        group.Name
                    )
                );
            if (!Equals(before.Line.Quantity, line.Quantity))
                changes.Add(new IngredientAmountChanged(before.Line, line));
            if (!string.Equals(before.Line.Food, line.Food, StringComparison.Ordinal))
                changes.Add(new IngredientFoodChanged(before.Line, line));
            if (before.Line.SubRecipeId != line.SubRecipeId)
                changes.Add(new IngredientSubRecipeChanged(before.Line, line));
            if (!string.Equals(before.Line.Note, line.Note, StringComparison.Ordinal))
                changes.Add(new IngredientNoteChanged(before.Line, line));
            if (!string.Equals(before.Line.Text, line.Text, StringComparison.Ordinal))
                changes.Add(new IngredientTextChanged(before.Line, line));
        }
        changes.AddRange(
            from.IngredientGroups.SelectMany(g => g.Lines.Select(l => (Line: l, Group: g)))
                .Where(x => !newLineIds.Contains(x.Line.Id))
                .Select(x => new IngredientLineRemoved(x.Line, x.Group.Id, x.Group.Name))
        );

        foreach (var group in to.IngredientGroups)
            if (
                oldGroups.TryGetValue(group.Id, out var before)
                && IsReordered(before.Lines.Select(l => l.Id), group.Lines.Select(l => l.Id))
            )
                changes.Add(
                    new RecipePartsReordered(RecipePart.IngredientLines, group.Id, group.Name)
                );
    }

    private static void AddStepChanges(Recipe from, Recipe to, List<RecipeChange> changes)
    {
        var oldGroups = from.StepGroups.ToDictionary(g => g.Id);
        var newGroups = to.StepGroups.ToDictionary(g => g.Id);
        var oldSteps = from
            .StepGroups.SelectMany(g => g.Steps.Select(s => (Step: s, Group: g)))
            .ToDictionary(x => x.Step.Id);
        var newStepIds = to.StepGroups.SelectMany(g => g.Steps).Select(s => s.Id).ToHashSet();

        foreach (var group in to.StepGroups)
        {
            if (!oldGroups.TryGetValue(group.Id, out var before))
                changes.Add(new StepGroupAdded(group.Id, group.Name));
            else if (!string.Equals(before.Name, group.Name, StringComparison.Ordinal))
                changes.Add(new StepGroupRenamed(group.Id, before.Name, group.Name));
        }
        changes.AddRange(
            from.StepGroups.Where(g => !newGroups.ContainsKey(g.Id))
                .Select(g => new StepGroupRemoved(g.Id, g.Name))
        );
        if (IsReordered(from.StepGroups.Select(g => g.Id), to.StepGroups.Select(g => g.Id)))
            changes.Add(new RecipePartsReordered(RecipePart.StepGroups, null, null));

        foreach (var group in to.StepGroups)
        foreach (var step in group.Steps)
        {
            if (!oldSteps.TryGetValue(step.Id, out var before))
            {
                changes.Add(new StepAdded(step, group.Id, group.Name));
                continue;
            }
            if (before.Group.Id != group.Id)
                changes.Add(
                    new StepMoved(step, before.Group.Id, before.Group.Name, group.Id, group.Name)
                );
            if (!string.Equals(before.Step.Text, step.Text, StringComparison.Ordinal))
                changes.Add(new StepTextChanged(before.Step, step));
            if (HaveLinksChanged(before.Step, step))
                changes.Add(new StepLinksChanged(before.Step, step));
        }
        changes.AddRange(
            from.StepGroups.SelectMany(g => g.Steps.Select(s => (Step: s, Group: g)))
                .Where(x => !newStepIds.Contains(x.Step.Id))
                .Select(x => new StepRemoved(x.Step, x.Group.Id, x.Group.Name))
        );

        foreach (var group in to.StepGroups)
            if (
                oldGroups.TryGetValue(group.Id, out var before)
                && IsReordered(before.Steps.Select(s => s.Id), group.Steps.Select(s => s.Id))
            )
                changes.Add(new RecipePartsReordered(RecipePart.Steps, group.Id, group.Name));
    }

    /// <summary>Whether a step's links changed; after a text edit only the linked lines count.</summary>
    private static bool HaveLinksChanged(Step before, Step after) =>
        string.Equals(before.Text, after.Text, StringComparison.Ordinal)
            ? !before.Links.SequenceEqual(after.Links)
            : !before
                .Links.Select(l => l.LineId)
                .Order()
                .SequenceEqual(after.Links.Select(l => l.LineId).Order());

    /// <summary>Whether the ids present on both sides changed order.</summary>
    private static bool IsReordered(IEnumerable<Guid> before, IEnumerable<Guid> after)
    {
        var beforeIds = before.ToList();
        var afterIds = after.ToList();
        var common = beforeIds.Intersect(afterIds).ToHashSet();
        return !beforeIds.Where(common.Contains).SequenceEqual(afterIds.Where(common.Contains));
    }
}
