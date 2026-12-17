using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Why recipes of a cookbook look like the same dish.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CookbookDuplicateReason
{
    /// <summary>Two recipes were saved from one page.</summary>
    SameSource,

    /// <summary>Two recipes have the same title words, whatever the ingredients.</summary>
    MatchingNames,

    /// <summary>Two recipes have similar titles and nearly the same foods.</summary>
    SimilarContent,
}
