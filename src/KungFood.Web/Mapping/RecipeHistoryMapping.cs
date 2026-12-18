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
            TitleChanged c => Of(RecipeChangeKind.TitleChanged) with
            {
                Title = c.To,
                PreviousTitle = c.From,
            },
            IngredientGroupAdded c => Group(
                RecipeChangeKind.IngredientGroupAdded,
                c.GroupId,
                c.Name
            ),
            IngredientGroupRemoved c => Group(
                RecipeChangeKind.IngredientGroupRemoved,
                c.GroupId,
                c.Name
            ),
            IngredientGroupRenamed c => Group(
                RecipeChangeKind.IngredientGroupRenamed,
                c.GroupId,
                c.To
            ) with
            {
                PreviousGroupName = c.From,
            },
            IngredientLineAdded c => Group(
                RecipeChangeKind.IngredientLineAdded,
                c.GroupId,
                c.GroupName
            ) with
            {
                Line = c.Line.ToDetail(),
            },
            IngredientLineRemoved c => Group(
                RecipeChangeKind.IngredientLineRemoved,
                c.GroupId,
                c.GroupName
            ) with
            {
                Line = c.Line.ToDetail(),
            },
            IngredientLineMoved c => Group(
                RecipeChangeKind.IngredientLineMoved,
                c.ToGroupId,
                c.ToGroupName
            ) with
            {
                Line = c.Line.ToDetail(),
                PreviousGroupName = c.FromGroupName,
            },
            IngredientAmountChanged c => Line(
                RecipeChangeKind.IngredientAmountChanged,
                c.Before,
                c.After
            ),
            IngredientFoodChanged c => Line(
                RecipeChangeKind.IngredientFoodChanged,
                c.Before,
                c.After
            ),
            IngredientSubRecipeChanged c => Line(
                RecipeChangeKind.IngredientSubRecipeChanged,
                c.Before,
                c.After
            ),
            IngredientNoteChanged c => Line(
                RecipeChangeKind.IngredientNoteChanged,
                c.Before,
                c.After
            ),
            IngredientTextChanged c => Line(
                RecipeChangeKind.IngredientTextChanged,
                c.Before,
                c.After
            ),
            StepGroupAdded c => Group(RecipeChangeKind.StepGroupAdded, c.GroupId, c.Name),
            StepGroupRemoved c => Group(RecipeChangeKind.StepGroupRemoved, c.GroupId, c.Name),
            StepGroupRenamed c => Group(RecipeChangeKind.StepGroupRenamed, c.GroupId, c.To) with
            {
                PreviousGroupName = c.From,
            },
            StepAdded c => Group(RecipeChangeKind.StepAdded, c.GroupId, c.GroupName) with
            {
                Step = c.Step.ToDetail(),
            },
            StepRemoved c => Group(RecipeChangeKind.StepRemoved, c.GroupId, c.GroupName) with
            {
                Step = c.Step.ToDetail(),
            },
            StepMoved c => Group(RecipeChangeKind.StepMoved, c.ToGroupId, c.ToGroupName) with
            {
                Step = c.Step.ToDetail(),
                PreviousGroupName = c.FromGroupName,
            },
            StepTextChanged c => Of(RecipeChangeKind.StepTextChanged) with
            {
                Step = c.After.ToDetail(),
                PreviousStep = c.Before.ToDetail(),
            },
            StepLinksChanged c => Of(RecipeChangeKind.StepLinksChanged) with
            {
                Step = c.After.ToDetail(),
                PreviousStep = c.Before.ToDetail(),
            },
            RecipePartsReordered c => Group(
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
            YieldChanged c => Of(RecipeChangeKind.YieldChanged) with
            {
                Yield = c.To?.ToDetail(),
                PreviousYield = c.From?.ToDetail(),
            },
            TimeChanged c => Of(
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
            NoteAdded c => Of(RecipeChangeKind.NoteAdded) with { Note = c.Text },
            NoteRemoved c => Of(RecipeChangeKind.NoteRemoved) with { Note = c.Text },
            NoteChanged c => Of(RecipeChangeKind.NoteChanged) with
            {
                Note = c.To,
                PreviousNote = c.From,
            },
            TagAdded c => Of(RecipeChangeKind.TagAdded) with { Tag = c.Label },
            TagRemoved c => Of(RecipeChangeKind.TagRemoved) with { Tag = c.Label },
            _ => throw new InvalidOperationException($"No contract for {change.GetType().Name}."),
        };

    private static RecipeChangeDetail Of(RecipeChangeKind kind) =>
        new(kind, null, null, null, null, null, null, null, null, null, null);

    private static RecipeChangeDetail Group(RecipeChangeKind kind, Guid? groupId, string? name) =>
        Of(kind) with
        {
            GroupId = groupId,
            GroupName = name,
        };

    private static RecipeChangeDetail Line(
        RecipeChangeKind kind,
        IngredientLine before,
        IngredientLine after
    ) => Of(kind) with { Line = after.ToDetail(), PreviousLine = before.ToDetail() };
}
