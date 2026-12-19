namespace KungFood.Contracts;

/// <summary>One page of the admin activity log.</summary>
/// <param name="Entries">The entries on this page, newest first.</param>
/// <param name="Total">How many entries match the filters, across every page.</param>
/// <param name="Page">This page, from 1.</param>
/// <param name="PageSize">How many entries a page holds at most.</param>
public sealed record AdminActionList(
    IReadOnlyList<AdminActionEntry> Entries,
    int Total,
    int Page,
    int PageSize
);
