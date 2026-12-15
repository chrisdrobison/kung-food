using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a preference for the week asks.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ProposalPreferenceKind>))]
public enum ProposalPreferenceKind
{
    /// <summary>Between `min` and `max` of the week's meals are of the `meal` kind.</summary>
    [JsonStringEnumMemberName("nights")]
    Nights,

    /// <summary>The pick of `day` is of the `meal` kind.</summary>
    [JsonStringEnumMemberName("day")]
    Day,

    /// <summary>Recipes with the catalogue food `foodId` are preferred.</summary>
    [JsonStringEnumMemberName("use-food")]
    UseFood,

    /// <summary>A recipe with the catalogue food `foodId` is never proposed.</summary>
    [JsonStringEnumMemberName("avoid-food")]
    AvoidFood,
}
