using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A recipe with its groups, lines and steps in the order they were given.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="UpdatedAt">When it was last changed; the same as <c>createdAt</c> until the first update.</param>
/// <param name="Version">Starts at 1 and goes up by one on every update. An update sends the version it started from.</param>
/// <param name="IngredientGroups">The ingredient groups in order.</param>
/// <param name="StepGroups">The step groups in order.</param>
/// <param name="Provenance">Where the recipe came from. Null for a recipe written by hand.</param>
/// <param name="Photo">The recipe's photo, kept beside the recipe and not part of its versions. Absent when it has none.</param>
public sealed record RecipeDetail(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version,
    IReadOnlyList<IngredientGroupDetail> IngredientGroups,
    IReadOnlyList<StepGroupDetail> StepGroups,
    RecipeProvenanceDetail? Provenance = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null
);
