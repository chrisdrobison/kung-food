using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One recipe in a list.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none.</param>
/// <param name="Tags">The recipe's tags as they were typed, in order. Empty when none.</param>
/// <param name="LastCookedOn">The newest date the recipe was cooked on, <c>yyyy-MM-dd</c>. Absent when it has no cook log entry.</param>
/// <param name="TotalMinutes">The recipe's total time in minutes, or when it has none but has both prep and cook time, their sum: the time the recipe page shows. Absent when neither.</param>
/// <param name="Match">Where a search matched the recipe. Absent when the list is not a search result or the title matched.</param>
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalMinutes = null
);
