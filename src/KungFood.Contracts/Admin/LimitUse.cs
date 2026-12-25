using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How full a limit is. No limit, or a limit of 0, is always fine.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LimitUse
{
    /// <summary>Under 90 % of the limit.</summary>
    [JsonStringEnumMemberName("fine")]
    Fine,

    /// <summary>From 90 % of the limit.</summary>
    [JsonStringEnumMemberName("close")]
    Close,

    /// <summary>At or over the limit.</summary>
    [JsonStringEnumMemberName("reached")]
    Reached,
}
