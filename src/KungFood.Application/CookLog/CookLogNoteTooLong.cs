using FluentResults;

namespace KungFood.Application.CookLog;

/// <summary>A note on the entry or on a verdict is longer than its limit.</summary>
public sealed class CookLogNoteTooLong(int limit, Guid? eaterId = null)
    : Error("a note is too long")
{
    public int Limit { get; } = limit;

    /// <summary>The eater whose verdict's note it is; null for the entry's own note.</summary>
    public Guid? EaterId { get; } = eaterId;
}
