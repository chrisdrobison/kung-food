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
}
