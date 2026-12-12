namespace KungFood.Integration.Tests.UseCases;

/// <summary>A clock each test sets for itself: the time follows the test's own calls, so tests that share the system never share a time.</summary>
public sealed class AmbientClock : TimeProvider
{
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private readonly AsyncLocal<DateTimeOffset?> _now = new();

    public override DateTimeOffset GetUtcNow() => _now.Value ?? Start;

    // Whole seconds only: Postgres keeps microseconds, and a time read back must equal the time set.
    public void Set(DateTimeOffset now) =>
        _now.Value = new DateTimeOffset(
            now.Ticks - now.Ticks % TimeSpan.TicksPerSecond,
            now.Offset
        );

    public DateTimeOffset Advance(TimeSpan by)
    {
        Set(GetUtcNow() + by);
        return GetUtcNow();
    }
}
