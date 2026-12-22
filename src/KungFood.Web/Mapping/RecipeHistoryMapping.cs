using KungFood.Contracts;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Mapping;

internal static class RecipeHistoryMapping
{
    public static RecipeVersionSummary ToSummary(this RecipeVersionListing version) =>
        new(version.Version, version.SavedBy, version.SavedByName, version.SavedAt);

    public static RecipeChangeDetail ToDetail(this RecipeChange change) =>
        change switch
        {
            TitleChanged c => CreateChange(RecipeChangeKind.TitleChanged) with
            {
                Title = c.To,
                PreviousTitle = c.From,
            },
            IngredientGroupAdded c => CreateGroupChange(
                RecipeChangeKind.IngredientGroupAdded,
                c.GroupId,
                c.Name
            ),
            IngredientGroupRemoved c => CreateGroupChange(
                RecipeChangeKind.IngredientGroupRemoved,
                c.GroupId,
                c.Name
            ),
            IngredientGroupRenamed c => CreateGroupChange(
                RecipeChangeKind.IngredientGroupRenamed,
                c.GroupId,
                c.To
            ) with
            {
                PreviousGroupName = c.From,
            },
            IngredientLineAdded c => CreateGroupChange(
                RecipeChangeKind.IngredientLineAdded,
                c.GroupId,
                c.GroupName
            ) with
            {
                Line = c.Line.ToDetail(),
            },
            IngredientLineRemoved c => CreateGroupChange(
                RecipeChangeKind.IngredientLineRemoved,
                c.GroupId,
                c.GroupName
            ) with
            {
                Line = c.Line.ToDetail(),
            },
            IngredientLineMoved c => CreateGroupChange(
                RecipeChangeKind.IngredientLineMoved,
                c.ToGroupId,
                c.ToGroupName
            ) with
            {
                Line = c.Line.ToDetail(),
                PreviousGroupName = c.FromGroupName,
            },
            IngredientAmountChanged c => CreateLineChange(
                RecipeChangeKind.IngredientAmountChanged,
                c.Before,
                c.After
            ),
            IngredientFoodChanged c => CreateLineChange(
                RecipeChangeKind.IngredientFoodChanged,
                c.Before,
                c.After
            ),
            IngredientSubRecipeChanged c => CreateLineChange(
                RecipeChangeKind.IngredientSubRecipeChanged,
                c.Before,
                c.After
            ),
            IngredientNoteChanged c => CreateLineChange(
                RecipeChangeKind.IngredientNoteChanged,
                c.Before,
                c.After
            ),
            IngredientTextChanged c => CreateLineChange(
                RecipeChangeKind.IngredientTextChanged,
                c.Before,
                c.After
            ),
            StepGroupAdded c => CreateGroupChange(
                RecipeChangeKind.StepGroupAdded,
                c.GroupId,
                c.Name
            ),
            StepGroupRemoved c => CreateGroupChange(
                RecipeChangeKind.StepGroupRemoved,
                c.GroupId,
                c.Name
            ),
            StepGroupRenamed c => CreateGroupChange(
                RecipeChangeKind.StepGroupRenamed,
                c.GroupId,
                c.To
            ) with
            {
                PreviousGroupName = c.From,
            },
            StepAdded c => CreateGroupChange(
                RecipeChangeKind.StepAdded,
                c.GroupId,
                c.GroupName
            ) with
            {
                Step = c.Step.ToDetail(),
            },
            StepRemoved c => CreateGroupChange(
                RecipeChangeKind.StepRemoved,
                c.GroupId,
                c.GroupName
            ) with
            {
                Step = c.Step.ToDetail(),
            },
            StepMoved c => CreateGroupChange(
                RecipeChangeKind.StepMoved,
                c.ToGroupId,
                c.ToGroupName
            ) with
            {
                Step = c.Step.ToDetail(),
                PreviousGroupName = c.FromGroupName,
            },
            StepTextChanged c => CreateChange(RecipeChangeKind.StepTextChanged) with
            {
                Step = c.After.ToDetail(),
                PreviousStep = c.Before.ToDetail(),
            },
            StepLinksChanged c => CreateChange(RecipeChangeKind.StepLinksChanged) with
            {
                Step = c.After.ToDetail(),
                PreviousStep = c.Before.ToDetail(),
            },
            RecipePartsReordered c => CreateGroupChange(
                RecipeChangeKind.PartsReordered,
                c.GroupId,
                c.GroupName
            ) with
            {
                Part = c.Part switch
                {
                    RecipePart.IngredientGroups => RecipePartKind.IngredientGroups,
                    RecipePart.IngredientLines => RecipePartKind.IngredientLines,
                    RecipePart.StepGroups => RecipePartKind.StepGroups,
                    RecipePart.Notes => RecipePartKind.Notes,
                    _ => RecipePartKind.Steps,
                },
            },
            YieldChanged c => CreateChange(RecipeChangeKind.YieldChanged) with
            {
                Yield = c.To?.ToDetail(),
                PreviousYield = c.From?.ToDetail(),
            },
            TimeChanged c => CreateChange(
                c.Time switch
                {
                    RecipeTime.Prep => RecipeChangeKind.PrepTimeChanged,
                    RecipeTime.Cook => RecipeChangeKind.CookTimeChanged,
                    _ => RecipeChangeKind.TotalTimeChanged,
                }
            ) with
            {
                Minutes = c.ToMinutes,
                PreviousMinutes = c.FromMinutes,
            },
            NoteAdded c => CreateChange(RecipeChangeKind.NoteAdded) with { Note = c.Text },
            NoteRemoved c => CreateChange(RecipeChangeKind.NoteRemoved) with { Note = c.Text },
            NoteChanged c => CreateChange(RecipeChangeKind.NoteChanged) with
            {
                Note = c.To,
                PreviousNote = c.From,
            },
            TagAdded c => CreateChange(RecipeChangeKind.TagAdded) with { Tag = c.Label },
            TagRemoved c => CreateChange(RecipeChangeKind.TagRemoved) with { Tag = c.Label },
            _ => throw new InvalidOperationException($"No contract for {change.GetType().Name}."),
        };

    private static RecipeChangeDetail CreateChange(RecipeChangeKind kind) =>
        new(kind, null, null, null, null, null, null, null, null, null, null);

    private static RecipeChangeDetail CreateGroupChange(
        RecipeChangeKind kind,
        Guid? groupId,
        string? name
    ) => CreateChange(kind) with { GroupId = groupId, GroupName = name };

    private static RecipeChangeDetail CreateLineChange(
        RecipeChangeKind kind,
        IngredientLine before,
        IngredientLine after
    ) => CreateChange(kind) with { Line = after.ToDetail(), PreviousLine = before.ToDetail() };
}
