using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The day is not in the week, or the position is below 0.</summary>
public sealed class PlannedPlaceInvalid(bool dayOutsideWeek)
    : Error(dayOutsideWeek ? "the day is not in the week" : "the position is below 0")
{
    public bool DayOutsideWeek { get; } = dayOutsideWeek;
}
