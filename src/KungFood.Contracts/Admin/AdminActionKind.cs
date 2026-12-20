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

    /// <summary>Disabled an account.</summary>
    [JsonStringEnumMemberName("account-disabled")]
    AccountDisabled,

    /// <summary>Enabled a disabled account.</summary>
    [JsonStringEnumMemberName("account-enabled")]
    AccountEnabled,

    /// <summary>Made sign-ups invite only.</summary>
    [JsonStringEnumMemberName("sign-ups-closed")]
    SignUpsClosed,

    /// <summary>Opened sign-ups to anyone.</summary>
    [JsonStringEnumMemberName("sign-ups-opened")]
    SignUpsOpened,

    /// <summary>Made a sign-up invite.</summary>
    [JsonStringEnumMemberName("sign-up-invite-made")]
    SignUpInviteMade,

    /// <summary>Withdrew a sign-up invite.</summary>
    [JsonStringEnumMemberName("sign-up-invite-revoked")]
    SignUpInviteRevoked,

    /// <summary>Saved the server's default monthly model budget.</summary>
    [JsonStringEnumMemberName("model-budget-default-set")]
    ModelBudgetDefaultSet,

    /// <summary>Gave a household its own monthly model budget.</summary>
    [JsonStringEnumMemberName("household-budget-set")]
    HouseholdBudgetSet,

    /// <summary>Took a household's own budget away, so it has the server's default.</summary>
    [JsonStringEnumMemberName("household-budget-cleared")]
    HouseholdBudgetCleared,

    /// <summary>Saved the server's monthly model ceiling for every household together.</summary>
    [JsonStringEnumMemberName("model-ceiling-set")]
    ModelCeilingSet,

    /// <summary>Took the server's model ceiling away, so there is none.</summary>
    [JsonStringEnumMemberName("model-ceiling-cleared")]
    ModelCeilingCleared,

    /// <summary>Suspended a household: its members cannot open it and outsiders see its links as missing.</summary>
    [JsonStringEnumMemberName("household-suspended")]
    HouseholdSuspended,

    /// <summary>Resumed a suspended household.</summary>
    [JsonStringEnumMemberName("household-resumed")]
    HouseholdResumed,

    /// <summary>Saved the server's default storage quota per household.</summary>
    [JsonStringEnumMemberName("storage-quota-default-set")]
    StorageQuotaDefaultSet,

    /// <summary>Gave a household its own storage quota.</summary>
    [JsonStringEnumMemberName("household-storage-quota-set")]
    HouseholdStorageQuotaSet,

    /// <summary>Took a household's own storage quota away, so it has the server's default.</summary>
    [JsonStringEnumMemberName("household-storage-quota-cleared")]
    HouseholdStorageQuotaCleared,

    /// <summary>Deleted a suspended household and everything in it.</summary>
    [JsonStringEnumMemberName("household-deleted")]
    HouseholdDeleted,

    /// <summary>Deleted an account, the person's own or another's.</summary>
    [JsonStringEnumMemberName("account-deleted")]
    AccountDeleted,
}
