using KungFood.Domain.Admin;

namespace KungFood.DataSources.Postgres.Admin;

/// <summary>The words the AdminActions table and the API use for actions and targets.</summary>
internal static class AdminActionNames
{
    public const string Granted = "admin-granted";
    public const string Revoked = "admin-revoked";
    public const string Disabled = "account-disabled";
    public const string Enabled = "account-enabled";
    public const string SignUpsClosed = "sign-ups-closed";
    public const string SignUpsOpened = "sign-ups-opened";
    public const string SignUpInviteMade = "sign-up-invite-made";
    public const string SignUpInviteRevoked = "sign-up-invite-revoked";
    public const string ModelBudgetDefaultSet = "model-budget-default-set";
    public const string HouseholdBudgetSet = "household-budget-set";
    public const string HouseholdBudgetCleared = "household-budget-cleared";
    public const string ModelCeilingSet = "model-ceiling-set";
    public const string ModelCeilingCleared = "model-ceiling-cleared";
    public const string HouseholdSuspended = "household-suspended";
    public const string HouseholdResumed = "household-resumed";
    public const string StorageQuotaDefaultSet = "storage-quota-default-set";
    public const string HouseholdStorageQuotaSet = "household-storage-quota-set";
    public const string HouseholdStorageQuotaCleared = "household-storage-quota-cleared";
    public const string HouseholdDeleted = "household-deleted";
    public const string AccountDeleted = "account-deleted";
    public const string Account = "account";
    public const string Server = "server";
    public const string SignUpInvite = "sign-up-invite";
    public const string Household = "household";

    public static AdminActionKind ParseActionKind(string action) =>
        action switch
        {
            Granted => AdminActionKind.AdminGranted,
            Revoked => AdminActionKind.AdminRevoked,
            Disabled => AdminActionKind.AccountDisabled,
            Enabled => AdminActionKind.AccountEnabled,
            SignUpsClosed => AdminActionKind.SignUpsClosed,
            SignUpsOpened => AdminActionKind.SignUpsOpened,
            SignUpInviteMade => AdminActionKind.SignUpInviteMade,
            SignUpInviteRevoked => AdminActionKind.SignUpInviteRevoked,
            ModelBudgetDefaultSet => AdminActionKind.ModelBudgetDefaultSet,
            HouseholdBudgetSet => AdminActionKind.HouseholdBudgetSet,
            HouseholdBudgetCleared => AdminActionKind.HouseholdBudgetCleared,
            ModelCeilingSet => AdminActionKind.ModelCeilingSet,
            ModelCeilingCleared => AdminActionKind.ModelCeilingCleared,
            HouseholdSuspended => AdminActionKind.HouseholdSuspended,
            HouseholdResumed => AdminActionKind.HouseholdResumed,
            StorageQuotaDefaultSet => AdminActionKind.StorageQuotaDefaultSet,
            HouseholdStorageQuotaSet => AdminActionKind.HouseholdStorageQuotaSet,
            HouseholdStorageQuotaCleared => AdminActionKind.HouseholdStorageQuotaCleared,
            HouseholdDeleted => AdminActionKind.HouseholdDeleted,
            AccountDeleted => AdminActionKind.AccountDeleted,
            _ => throw new InvalidOperationException($"Unknown admin action '{action}'."),
        };

    public static AdminTargetKind ParseTargetKind(string kind) =>
        kind switch
        {
            Account => AdminTargetKind.Account,
            Server => AdminTargetKind.Server,
            SignUpInvite => AdminTargetKind.SignUpInvite,
            Household => AdminTargetKind.Household,
            _ => throw new InvalidOperationException($"Unknown admin target kind '{kind}'."),
        };
}
