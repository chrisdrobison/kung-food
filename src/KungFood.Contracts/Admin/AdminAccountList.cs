namespace KungFood.Contracts;

/// <summary>One page of the admin Accounts list.</summary>
/// <param name="Accounts">The accounts on this page, newest first.</param>
/// <param name="Total">How many accounts match the search, across every page.</param>
/// <param name="Page">This page, from 1.</param>
/// <param name="PageSize">How many accounts a page holds at most.</param>
public sealed record AdminAccountList(
    IReadOnlyList<AdminAccount> Accounts,
    int Total,
    int Page,
    int PageSize
);
