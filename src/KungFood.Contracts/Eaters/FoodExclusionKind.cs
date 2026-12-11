using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Why an eater does not eat a food.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FoodExclusionKind
{
    /// <summary>They are allergic to it.</summary>
    Allergy,

    /// <summary>They do not eat it, for another reason.</summary>
    Avoids,
}
