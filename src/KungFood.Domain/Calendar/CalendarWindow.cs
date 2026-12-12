namespace KungFood.Domain.Calendar;

/// <summary>The weeks a feed holds, named by their Mondays, both ends included.</summary>
public sealed record CalendarWindow(DateOnly FirstMonday, DateOnly LastMonday)
{
    public IEnumerable<DateOnly> Mondays()
    {
        for (var monday = FirstMonday; monday <= LastMonday; monday = monday.AddDays(7))
            yield return monday;
    }
}
