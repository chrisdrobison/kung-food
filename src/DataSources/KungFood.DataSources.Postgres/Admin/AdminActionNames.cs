using KungFood.Domain.Admin;

namespace KungFood.DataSources.Postgres.Admin;

// The words the AdminActions table keeps, which are also the words of the API.
internal static class AdminActionNames
{
    public const string Granted = "admin-granted";
    public const string Revoked = "admin-revoked";
    public const string Disabled = "account-disabled";
    public const string Enabled = "account-enabled";
    public const string SignUpsClosed = "sign-ups-closed";
    public const string SignUpsOpened = "sign-ups-opened";
    public const string Account = "account";
    public const string Server = "server";

    public static AdminActionKind KindOf(string action) =>
        action switch
        {
            Granted => AdminActionKind.AdminGranted,
            Revoked => AdminActionKind.AdminRevoked,
            Disabled => AdminActionKind.AccountDisabled,
            Enabled => AdminActionKind.AccountEnabled,
            SignUpsClosed => AdminActionKind.SignUpsClosed,
            SignUpsOpened => AdminActionKind.SignUpsOpened,
            _ => throw new InvalidOperationException($"Unknown admin action '{action}'."),
        };

    public static AdminTargetKind TargetKindOf(string kind) =>
        kind switch
        {
            Account => AdminTargetKind.Account,
            Server => AdminTargetKind.Server,
            _ => throw new InvalidOperationException($"Unknown admin target kind '{kind}'."),
        };
}
