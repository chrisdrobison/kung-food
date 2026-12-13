namespace KungFood.Integration.Tests.UseCases;

/// <summary>A clock whose timers fire only when a test passes the time, for the one thing that waits minutes: a timeout.</summary>
public sealed class TimerClock : AmbientClock
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private TimeSpan _passed;

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    )
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Lets the time pass: every timer that comes due fires once.</summary>
    public void Pass(TimeSpan by)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _passed += by;
            due = [.. _timers.Where(t => t.DueAt <= _passed)];
        }

        foreach (var timer in due)
            timer.Fire(_passed);
    }

    private TimeSpan Now
    {
        get
        {
            lock (_gate)
                return _passed;
        }
    }

    private void Add(ManualTimer timer)
    {
        lock (_gate)
            if (!_timers.Contains(timer))
                _timers.Add(timer);
    }

    private void Remove(ManualTimer timer)
    {
        lock (_gate)
            _timers.Remove(timer);
    }

    private sealed class ManualTimer(TimerClock clock, TimerCallback callback, object? state)
        : ITimer
    {
        private TimeSpan _period = Timeout.InfiniteTimeSpan;

        public TimeSpan DueAt { get; private set; } = Timeout.InfiniteTimeSpan;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _period = period;
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                clock.Remove(this);
                return true;
            }

            DueAt = clock.Now + dueTime;
            clock.Add(this);
            return true;
        }

        public void Fire(TimeSpan now)
        {
            if (_period == Timeout.InfiniteTimeSpan || _period == TimeSpan.Zero)
                clock.Remove(this);
            else
                DueAt = now + _period;
            callback(state);
        }

        public void Dispose() => clock.Remove(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
