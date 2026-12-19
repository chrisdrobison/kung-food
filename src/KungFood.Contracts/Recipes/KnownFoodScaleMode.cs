using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How a food's amount behaves when a recipe is scaled.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<KnownFoodScaleMode>))]
public enum KnownFoodScaleMode
{
    /// <summary>The amount scales in proportion and is shown as usual.</summary>
    [JsonStringEnumMemberName("linear")]
    Linear,

    /// <summary>A count that cannot be split: a fractional result shows as the whole numbers around it.</summary>
    [JsonStringEnumMemberName("discrete")]
    Discrete,

    /// <summary>Seasoning: shown in full, with a note to taste and adjust when scaled up.</summary>
    [JsonStringEnumMemberName("sublinear")]
    Sublinear,

    /// <summary>A line that does not grow with the recipe: shown as written, with a note that it is not scaled.</summary>
    [JsonStringEnumMemberName("fixed")]
    Fixed,

    /// <summary>A line left to the cook: shown as to taste whenever the recipe is scaled.</summary>
    [JsonStringEnumMemberName("toTaste")]
    ToTaste,
}
