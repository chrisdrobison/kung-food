using KungFood.Domain.CookLog;

namespace KungFood.Domain.Planning;

/// <summary>The whole points table a recipe is ranked by for a day. Integers only; the same facts always give the same total.</summary>
public static class WeekProposalScoring
{
    public const int Loved = 3;
    public const int Liked = 2;
    public const int Tolerated = 0;
    public const int Refused = -8;

    public const int NeverCooked = 2;
    public const int CookedWithin14Days = -6;
    public const int Cooked15To28DaysBefore = 0;
    public const int Cooked29To56DaysBefore = 2;
    public const int CookedOver56DaysBefore = 4;

    public const int PlannedLastWeek = -4;

    public const int NoTimeOnBudgetedNight = -2;

    public static int ForVerdict(Verdict verdict) =>
        verdict switch
        {
            Verdict.Loved => Loved,
            Verdict.Liked => Liked,
            Verdict.Tolerated => Tolerated,
            _ => Refused,
        };

    /// <summary>The points for the days between the last time it was cooked and <paramref name="day"/>; a recipe never cooked has none to count.</summary>
    public static int ForRecency(DateOnly? lastCooked, DateOnly day)
    {
        if (lastCooked is not { } cooked)
            return NeverCooked;
        var days = day.DayNumber - cooked.DayNumber;
        return days <= 14 ? CookedWithin14Days
            : days <= 28 ? Cooked15To28DaysBefore
            : days <= 56 ? Cooked29To56DaysBefore
            : CookedOver56DaysBefore;
    }
}
