using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The colour a cookbook's book is drawn in.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CookbookColour
{
    /// <summary>Green.</summary>
    Green,

    /// <summary>Rust.</summary>
    Rust,

    /// <summary>Saffron.</summary>
    Saffron,

    /// <summary>Blue.</summary>
    Blue,

    /// <summary>Cream.</summary>
    Cream,

    /// <summary>Plum.</summary>
    Plum,
}
