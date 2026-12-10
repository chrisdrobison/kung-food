using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Which part of a recipe a search matched.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RecipeMatchKind
{
    /// <summary>The title. A result whose title matched carries no match, so this is not sent today.</summary>
    Title,

    /// <summary>An ingredient line.</summary>
    Ingredient,

    /// <summary>A step.</summary>
    Step,

    /// <summary>A note.</summary>
    Note,

    /// <summary>A tag. The match text is the tag as typed.</summary>
    Tag,
}
