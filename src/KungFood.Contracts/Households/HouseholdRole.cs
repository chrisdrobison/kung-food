using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a member may do in a household.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HouseholdRole
{
    /// <summary>May do everything a member may, and manage the household.</summary>
    Owner,

    /// <summary>Uses the household's data.</summary>
    Member,
}
