using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What an instance admin did.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AdminActionKind
{
    /// <summary>Made an account an admin.</summary>
    [JsonStringEnumMemberName("admin-granted")]
    AdminGranted,

    /// <summary>Took admin from an account.</summary>
    [JsonStringEnumMemberName("admin-revoked")]
    AdminRevoked,
}
