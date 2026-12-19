namespace KungFood.Domain.Admin;

/// <summary>One page of the audit log, newest first.</summary>
/// <param name="Total">How many entries match, across every page.</param>
public sealed record AdminActionPage(
    IReadOnlyList<AdminActionEntry> Entries,
    int Total,
    int Page,
    int PageSize
)
{
    public const int Size = 50;
}
