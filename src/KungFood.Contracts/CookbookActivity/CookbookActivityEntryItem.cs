using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One entry of a cookbook's activity.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="RecipeTitle">The recipe's title now.</param>
/// <param name="At">When it happened. For several saves in a row by one person, the last.</param>
/// <param name="IsNew">Whether it is new for the signed-in person: another household did it after they last looked.</param>
/// <param name="PersonName">Who did it, by the name they have now. Absent when their account is gone.</param>
/// <param name="HouseholdName">The name their household has now. Absent when it is gone.</param>
/// <param name="Comment">What the comment says, as plain text with its line breaks. Only for a comment.</param>
public sealed record CookbookActivityEntryItem(
    CookbookActivityKind Kind,
    Guid RecipeId,
    string RecipeTitle,
    DateTimeOffset At,
    bool IsNew,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? PersonName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? HouseholdName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Comment = null
);
