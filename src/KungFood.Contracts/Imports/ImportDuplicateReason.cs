using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Why a recipe the household already has is reported as a duplicate of an import.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportDuplicateReason
{
    /// <summary>The recipe was imported from the same page.</summary>
    SameSource,

    /// <summary>The recipe has nearly the same title and nearly the same foods.</summary>
    SimilarContent,
}
