using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How a planned meal went.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlannedOutcomeKind
{
    /// <summary>Nothing is recorded. Every eating-out and leftovers meal reads like this.</summary>
    None,

    /// <summary>A cook log entry answers the meal.</summary>
    Cooked,

    /// <summary>The member said the meal was not cooked.</summary>
    Skipped,
}
