using KungFood.Domain.Admin;

namespace KungFood.DataSources.Postgres.Admin;

/// <summary>The words the ServerSettings table keeps.</summary>
internal static class ServerSettingNames
{
    public const string Open = "open";
    public const string InviteOnly = "invite-only";

    public static string ToWord(SignUpMode mode) =>
        mode switch
        {
            SignUpMode.Open => Open,
            SignUpMode.InviteOnly => InviteOnly,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };

    public static SignUpMode ParseSignUpMode(string word) =>
        word switch
        {
            Open => SignUpMode.Open,
            InviteOnly => SignUpMode.InviteOnly,
            _ => throw new InvalidOperationException($"Unknown sign-up mode '{word}'."),
        };
}
