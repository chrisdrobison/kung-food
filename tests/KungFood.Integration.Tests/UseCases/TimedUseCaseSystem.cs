namespace KungFood.Integration.Tests.UseCases;

/// <summary>A use-case system of its own whose timers a test fires by passing time (<see cref="TimerClock"/>). Only tests of a timeout use it.</summary>
public sealed class TimedUseCaseSystem() : UseCaseSystem(new TimerClock(), "usecases_timed")
{
    public TimerClock Timers => (TimerClock)Clock;
}
