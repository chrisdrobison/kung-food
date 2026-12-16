using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How much a proposal prefers recipes whose foods the pantry already has. A preference, never a rule: a wish still wins.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ProposalPantryFirst>))]
public enum ProposalPantryFirst
{
    /// <summary>The pantry is not looked at.</summary>
    [JsonStringEnumMemberName("off")]
    Off,

    /// <summary>A recipe loses a little for each main food the pantry lacks.</summary>
    [JsonStringEnumMemberName("some")]
    Some,

    /// <summary>A recipe loses a lot for each main food the pantry lacks.</summary>
    [JsonStringEnumMemberName("most")]
    Most,
}
