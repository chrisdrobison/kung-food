using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How wishes cannot all be met.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WishConflictKind>))]
public enum WishConflictKind
{
    /// <summary>Two different kinds of meal asked for the same day.</summary>
    [JsonStringEnumMemberName("same-day")]
    SameDay,

    /// <summary>The same food to use and to avoid.</summary>
    [JsonStringEnumMemberName("food-both")]
    FoodBoth,

    /// <summary>The minimums add up to more nights than the week has.</summary>
    [JsonStringEnumMemberName("too-many-nights")]
    TooManyNights,

    /// <summary>A minimum of a kind above a maximum of the same kind.</summary>
    [JsonStringEnumMemberName("min-above-max")]
    MinAboveMax,
}
