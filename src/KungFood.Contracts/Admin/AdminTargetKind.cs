using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What kind of thing an admin action was done to.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AdminTargetKind
{
    /// <summary>An account.</summary>
    [JsonStringEnumMemberName("account")]
    Account,

    /// <summary>A server setting.</summary>
    [JsonStringEnumMemberName("server")]
    Server,

    /// <summary>A sign-up invite.</summary>
    [JsonStringEnumMemberName("sign-up-invite")]
    SignUpInvite,

    /// <summary>A household.</summary>
    [JsonStringEnumMemberName("household")]
    Household,
}
