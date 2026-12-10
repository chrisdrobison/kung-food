using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What an eater thought of a recipe on one day it was cooked. No verdict is sent as no verdict.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CookLogVerdictKind
{
    /// <summary>A favourite.</summary>
    Loved,

    /// <summary>Good.</summary>
    Liked,

    /// <summary>Ate it without complaint.</summary>
    Tolerated,

    /// <summary>Would not eat it.</summary>
    Refused,
}
