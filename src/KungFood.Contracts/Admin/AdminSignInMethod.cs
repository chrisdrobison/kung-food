using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A way an account can sign in.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AdminSignInMethod
{
    /// <summary>A passkey.</summary>
    [JsonStringEnumMemberName("passkey")]
    Passkey,

    /// <summary>A password.</summary>
    [JsonStringEnumMemberName("password")]
    Password,

    /// <summary>A Google account.</summary>
    [JsonStringEnumMemberName("google")]
    Google,
}
