using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Who may create an account on this server.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SignUpMode
{
    /// <summary>Anyone who opens the server.</summary>
    [JsonStringEnumMemberName("open")]
    Open,

    /// <summary>Only a person holding a usable household invitation.</summary>
    [JsonStringEnumMemberName("inviteOnly")]
    InviteOnly,
}
