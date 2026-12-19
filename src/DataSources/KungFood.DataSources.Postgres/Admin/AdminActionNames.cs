using KungFood.Domain.Admin;

namespace KungFood.DataSources.Postgres.Admin;

// The words the AdminActions table keeps, which are also the words of the API.
internal static class AdminActionNames
{
    public const string Granted = "admin-granted";
    public const string Revoked = "admin-revoked";
    public const string Disabled = "account-disabled";
    public const string Enabled = "account-enabled";
    public const string Account = "account";

    public static AdminActionKind KindOf(string action) =>
        action switch
        {
            Granted => AdminActionKind.AdminGranted,
            Revoked => AdminActionKind.AdminRevoked,
            Disabled => AdminActionKind.AccountDisabled,
            Enabled => AdminActionKind.AccountEnabled,
            _ => throw new InvalidOperationException($"Unknown admin action '{action}'."),
        };

    public static AdminTargetKind TargetKindOf(string kind) =>
        kind switch
        {
            Account => AdminTargetKind.Account,
            _ => throw new InvalidOperationException($"Unknown admin target kind '{kind}'."),
        };
}
