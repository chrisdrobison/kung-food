using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a change to a recipe did, in recipe terms. It says which members of the change are set.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RecipeChangeKind
{
    /// <summary>The title changed: <c>title</c> and <c>previousTitle</c>.</summary>
    TitleChanged,

    /// <summary>An ingredient group was added: <c>groupId</c> and <c>groupName</c>.</summary>
    IngredientGroupAdded,

    /// <summary>An ingredient group was removed: <c>groupId</c> and <c>groupName</c>.</summary>
    IngredientGroupRemoved,

    /// <summary>An ingredient group was renamed: <c>groupId</c>, <c>groupName</c> and <c>previousGroupName</c>.</summary>
    IngredientGroupRenamed,

    /// <summary>A line was added: <c>line</c>, and <c>groupId</c> and <c>groupName</c> of the group it is in.</summary>
    IngredientLineAdded,

    /// <summary>A line was removed: <c>line</c>, and <c>groupId</c> and <c>groupName</c> of the group it was in.</summary>
    IngredientLineRemoved,

    /// <summary>A line moved to another group: <c>line</c>, <c>groupId</c> and <c>groupName</c> of the new group, and <c>previousGroupName</c>.</summary>
    IngredientLineMoved,

    /// <summary>A line's quantity or unit changed: <c>line</c> as it is now and <c>previousLine</c>.</summary>
    IngredientAmountChanged,

    /// <summary>A line's food changed: <c>line</c> as it is now and <c>previousLine</c>.</summary>
    IngredientFoodChanged,

    /// <summary>A line's linked recipe was added, changed or removed: <c>line</c> as it is now and <c>previousLine</c>; the <c>subRecipe</c> of either may be absent.</summary>
    IngredientSubRecipeChanged,

    /// <summary>A line's note changed: <c>line</c> as it is now and <c>previousLine</c>.</summary>
    IngredientNoteChanged,

    /// <summary>A line's original text changed: <c>line</c> as it is now and <c>previousLine</c>.</summary>
    IngredientTextChanged,

    /// <summary>A step group was added: <c>groupId</c> and <c>groupName</c>.</summary>
    StepGroupAdded,

    /// <summary>A step group was removed: <c>groupId</c> and <c>groupName</c>.</summary>
    StepGroupRemoved,

    /// <summary>A step group was renamed: <c>groupId</c>, <c>groupName</c> and <c>previousGroupName</c>.</summary>
    StepGroupRenamed,

    /// <summary>A step was added: <c>step</c>, and <c>groupId</c> and <c>groupName</c> of the group it is in.</summary>
    StepAdded,

    /// <summary>A step was removed: <c>step</c>, and <c>groupId</c> and <c>groupName</c> of the group it was in.</summary>
    StepRemoved,

    /// <summary>A step moved to another group: <c>step</c>, <c>groupId</c> and <c>groupName</c> of the new group, and <c>previousGroupName</c>.</summary>
    StepMoved,

    /// <summary>A step's text changed: <c>step</c> as it is now and <c>previousStep</c>.</summary>
    StepTextChanged,

    /// <summary>The ingredient lines a step links changed: <c>step</c> as it is now and <c>previousStep</c>.</summary>
    StepLinksChanged,

    /// <summary>Parts that stayed in the recipe changed their order: <c>part</c>, and for lines and steps the group's <c>groupId</c> and <c>groupName</c>.</summary>
    PartsReordered,

    /// <summary>The yield was added, removed or changed: <c>yield</c> as it is now and <c>previousYield</c>; either may be absent.</summary>
    YieldChanged,

    /// <summary>The prep time was added, removed or changed: <c>minutes</c> now and <c>previousMinutes</c>; either may be absent.</summary>
    PrepTimeChanged,

    /// <summary>The cook time was added, removed or changed: <c>minutes</c> now and <c>previousMinutes</c>; either may be absent.</summary>
    CookTimeChanged,

    /// <summary>The total time was added, removed or changed: <c>minutes</c> now and <c>previousMinutes</c>; either may be absent.</summary>
    TotalTimeChanged,

    /// <summary>A note was added: <c>note</c>.</summary>
    NoteAdded,

    /// <summary>A note was removed: <c>note</c>.</summary>
    NoteRemoved,

    /// <summary>A note's text changed: <c>note</c> as it is now and <c>previousNote</c>.</summary>
    NoteChanged,

    /// <summary>A tag was added: <c>tag</c>.</summary>
    TagAdded,

    /// <summary>A tag was removed: <c>tag</c>.</summary>
    TagRemoved,
}
