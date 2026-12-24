using KungFood.Domain.Admin;
using KungFood.Domain.Storage;

namespace KungFood.Application.Admin;

/// <summary>What the admin Overview page counts.</summary>
/// <param name="Accounts">Every account, disabled ones included.</param>
/// <param name="DisabledAccounts">The accounts that cannot sign in.</param>
/// <param name="InstanceAdmins">The accounts that are instance admins.</param>
/// <param name="Households">The households not being deleted.</param>
/// <param name="SuspendedHouseholds">Those of them that are suspended.</param>
/// <param name="SignUpMode">Who may create an account.</param>
/// <param name="OpenSignUpInvites">The sign-up invites that are unused, unrevoked and unexpired now.</param>
/// <param name="StorageUsedBytes">The sum of the stored-file ledger over every household.</param>
/// <param name="SpendUsd">What every household's model calls cost this month.</param>
/// <param name="SpendMonthStart">The first instant of that month, in UTC.</param>
/// <param name="ModelCeilingUsd">The server's monthly model ceiling for every household together; null when none is saved.</param>
/// <param name="LatestStorageCheck">The latest reconcile of the bucket with the ledger, or null when none has run.</param>
/// <param name="HouseholdsToCheck">The households at or near a limit, or suspended.</param>
public sealed record AdminOverviewSummary(
    int Accounts,
    int DisabledAccounts,
    int InstanceAdmins,
    int Households,
    int SuspendedHouseholds,
    SignUpMode SignUpMode,
    int OpenSignUpInvites,
    long StorageUsedBytes,
    decimal SpendUsd,
    DateTimeOffset SpendMonthStart,
    decimal? ModelCeilingUsd,
    StorageCheck? LatestStorageCheck,
    HouseholdsToCheck HouseholdsToCheck
)
{
    /// <summary>Judges the month's spend against the server's ceiling.</summary>
    public LimitUse ModelCeilingUse => LimitUseRules.JudgeUse(SpendUsd, ModelCeilingUsd);
}
