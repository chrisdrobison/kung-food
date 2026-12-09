namespace KungFood.Domain.Models;

/// <summary>A calendar month in UTC, the period a household's budget is counted over.</summary>
public readonly record struct UsageMonth
{
    public UsageMonth(DateTimeOffset at)
    {
        var utc = at.UtcDateTime;
        Start = new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
    }

    /// <summary>The first instant of the month.</summary>
    public DateTimeOffset Start { get; }

    /// <summary>The first instant of the next month; a call at this instant belongs to the next month.</summary>
    public DateTimeOffset End => Start.AddMonths(1);
}
