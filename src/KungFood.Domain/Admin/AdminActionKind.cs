namespace KungFood.Domain.Admin;

/// <summary>What an instance admin did, as the audit log names it.</summary>
public enum AdminActionKind
{
    AdminGranted,
    AdminRevoked,
    AccountDisabled,
    AccountEnabled,
    SignUpsClosed,
    SignUpsOpened,
    SignUpInviteMade,
    SignUpInviteRevoked,
    ModelBudgetDefaultSet,
    HouseholdBudgetSet,
    HouseholdBudgetCleared,
    ModelCeilingSet,
    ModelCeilingCleared,
    HouseholdSuspended,
    HouseholdResumed,
    StorageQuotaDefaultSet,
    HouseholdStorageQuotaSet,
    HouseholdStorageQuotaCleared,
    HouseholdDeleted,
    AccountDeleted,
}
