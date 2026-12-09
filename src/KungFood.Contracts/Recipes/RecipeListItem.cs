using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One recipe in a list.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none.</param>
public sealed record RecipeListItem(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null
);
