using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One comment on a recipe in a cookbook.</summary>
/// <param name="Id">The comment's id.</param>
/// <param name="Text">What was said, as plain text with its line breaks.</param>
/// <param name="WrittenAt">When it was written.</param>
/// <param name="CanDelete">Whether the signed-in person may delete it: the one who wrote it, or any member of the household that has the cookbook.</param>
/// <param name="WriterName">The writer's name now. Absent when their account is gone.</param>
/// <param name="HouseholdName">The name of the writer's household now. Absent when it is gone.</param>
public sealed record RecipeCommentItem(
    Guid Id,
    string Text,
    DateTimeOffset WrittenAt,
    bool CanDelete,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? WriterName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? HouseholdName = null
);
