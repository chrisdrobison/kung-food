using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What the pantry says of one ingredient line of a recipe.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LineFit
{
    /// <summary>Its food is have or low in some location.</summary>
    OnHand,

    /// <summary>Its food is not on hand, or is a staple the pantry lists as out everywhere.</summary>
    ToBuy,

    /// <summary>A spice, oil or fat, or baking staple the pantry does not list.</summary>
    Staple,

    /// <summary>Its food is to buy, and something on hand can stand in for it.</summary>
    Substitute,

    /// <summary>The catalogue does not know its food.</summary>
    Unrecognised,
}
