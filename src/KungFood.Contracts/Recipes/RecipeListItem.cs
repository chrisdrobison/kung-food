using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One recipe in a list.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none.</param>
/// <param name="Tags">The recipe's tags as they were typed, in order. Empty when none.</param>
/// <param name="LastCookedOn">The newest date the recipe was cooked on, <c>yyyy-MM-dd</c>. Absent when it has no cook log entry, and in another household's cookbook.</param>
/// <param name="TotalMinutes">The recipe's total time in minutes, or when it has none but has both prep and cook time, their sum: the time the recipe page shows. Absent when neither.</param>
/// <param name="Match">Where a search matched the recipe. Absent when the list is not a search result or the title matched.</param>
/// <param name="Verdicts">The newest verdict of each eater in the household now, in the household's order. Absent when there is none, and in another household's cookbook.</param>
/// <param name="CookbookIds">The household's cookbooks that hold the recipe. Absent when none does, and in a cookbook's list.</param>
/// <param name="Shared">What the recipe is to the reader. Absent except in another household's cookbook.</param>
public sealed record RecipeListItem(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Tags,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipeMatchDetail? Match = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateOnly? LastCookedOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        int? TotalMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<RecipeListVerdictDetail>? Verdicts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<Guid>? CookbookIds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        SharedRecipeMarksDetail? Shared = null
);
