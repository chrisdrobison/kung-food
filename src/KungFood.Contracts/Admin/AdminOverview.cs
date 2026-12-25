namespace KungFood.Contracts;

/// <summary>What the admin Overview page counts.</summary>
/// <param name="Accounts">Every account, disabled ones included.</param>
/// <param name="DisabledAccounts">How many accounts cannot sign in.</param>
/// <param name="InstanceAdmins">How many accounts are instance admins.</param>
/// <param name="Households">The households not being deleted.</param>
/// <param name="SuspendedHouseholds">How many of them are suspended.</param>
/// <param name="SignUpMode">Who may create an account.</param>
/// <param name="OpenSignUpInvites">The sign-up invites that are unused, unrevoked and unexpired now.</param>
/// <param name="StorageUsedBytes">What every household has stored, exactly, in bytes.</param>
/// <param name="SpendUsd">What every household's model calls cost this month.</param>
/// <param name="SpendMonthStart">The first instant of that month, in UTC.</param>
/// <param name="ModelCeilingUsd">The most every household together may spend on models a month; null when there is no ceiling. At or over it, built-in AI is paused until the next month.</param>
/// <param name="StorageCheck">The latest reconcile of the bucket with the ledger; null when none has run.</param>
/// <param name="ModelCeilingUse">How full the ceiling is with this month's spend.</param>
/// <param name="HouseholdsToCheck">At most ten households not being deleted: those that reached a limit, then those close to one, then the suspended ones, each group by name. A suspended one is listed once, with the suspended.</param>
/// <param name="HouseholdsToCheckTotal">How many households there are to check, listed or not.</param>
public sealed record AdminOverview(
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
    AdminOverviewStorageCheck? StorageCheck,
    LimitUse ModelCeilingUse,
    IReadOnlyList<AdminHouseholdToCheck> HouseholdsToCheck,
    int HouseholdsToCheckTotal
);
