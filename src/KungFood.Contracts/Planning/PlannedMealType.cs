using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a planned meal is.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlannedMealType
{
    /// <summary>A recipe cooked at a scale.</summary>
    Recipe,

    /// <summary>A meal out: no recipe.</summary>
    EatingOut,

    /// <summary>The leftovers of an earlier recipe meal of the same week: no recipe and no scale of their own.</summary>
    Leftovers,
}
