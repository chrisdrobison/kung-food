namespace KungFood.Domain.Admin;

/// <summary>The counts and sums the admin Overview reads across every household.</summary>
public sealed record AdminOverviewCounts(
    int Accounts,
    int DisabledAccounts,
    int Households,
    int SuspendedHouseholds,
    long StorageUsedBytes,
    decimal SpendUsd
);
