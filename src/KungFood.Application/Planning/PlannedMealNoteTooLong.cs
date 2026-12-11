using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealNoteTooLong(int limit) : Error("the note is too long")
{
    public int Limit { get; } = limit;
}
