namespace KungFood.Contracts;

/// <summary>One page of the admin Households list.</summary>
/// <param name="Households">The households on this page.</param>
/// <param name="Total">How many households match the search, across every page.</param>
/// <param name="Page">This page, from 1.</param>
/// <param name="PageSize">How many households a page holds at most.</param>
public sealed record AdminHouseholdList(
    IReadOnlyList<AdminHousehold> Households,
    int Total,
    int Page,
    int PageSize
);
