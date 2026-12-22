using KungFood.Domain.Planning;

namespace KungFood.Repositories;

/// <summary>
/// Where each household's week plans are kept: one plan per household and week, made by the first change. Another household's plan is never reachable.
/// </summary>
public interface IWeekPlanRepository
{
    /// <summary>The household's plan for the week that starts on <paramref name="monday"/>, empty when it has none. Nothing is made.</summary>
    Task<WeekPlan> GetAsync(
        Guid householdId,
        DateOnly monday,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Holds the week so no other change to it runs at once, gives its plan to <paramref name="change"/> and keeps what that returns,
    /// making the week's plan if it had none. Nothing is kept, and null is returned, when <paramref name="change"/> returns null.
    /// Returns the plan as kept.
    /// </summary>
    Task<WeekPlan?> UpdateAsync(
        Guid householdId,
        DateOnly monday,
        Func<WeekPlan, WeekPlan?> change,
        CancellationToken cancellationToken = default
    );

    /// <summary>The first day on or after <paramref name="from"/> on which the household has planned the recipe, in any week, or null.</summary>
    Task<DateOnly?> FindNextPlannedDateAsync(
        Guid householdId,
        Guid recipeId,
        DateOnly from,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's plans for the weeks from <paramref name="firstMonday"/> to <paramref name="lastMonday"/>, both included, that hold a meal, earliest first.</summary>
    Task<IReadOnlyList<WeekPlan>> ListAsync(
        Guid householdId,
        DateOnly firstMonday,
        DateOnly lastMonday,
        CancellationToken cancellationToken = default
    );
}
