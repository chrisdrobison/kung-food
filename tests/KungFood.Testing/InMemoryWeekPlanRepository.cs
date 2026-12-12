using KungFood.Domain.Planning;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Week plans held in memory, one per household and week, made by the first change that keeps something. A change runs one at a time, as the lock makes it in Postgres.</summary>
public sealed class InMemoryWeekPlanRepository : IWeekPlanRepository
{
    private readonly object _lock = new();
    private readonly Dictionary<(Guid Household, DateOnly Monday), WeekPlan> _kept = [];

    public Task<WeekPlan> GetAsync(
        Guid householdId,
        DateOnly monday,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.GetValueOrDefault((householdId, monday)) ?? WeekPlanRules.Empty(monday)
            );
    }

    public Task<WeekPlan?> UpdateAsync(
        Guid householdId,
        DateOnly monday,
        Func<WeekPlan, WeekPlan?> change,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            var changed = change(
                _kept.GetValueOrDefault((householdId, monday)) ?? WeekPlanRules.Empty(monday)
            );
            if (changed is null)
                return Task.FromResult<WeekPlan?>(null);
            _kept[(householdId, monday)] = changed with
            {
                Meals = [.. changed.Meals.OrderBy(m => m.Day).ThenBy(m => m.Position)],
            };
            return Task.FromResult<WeekPlan?>(changed);
        }
    }

    public Task<DateOnly?> NextPlannedAsync(
        Guid householdId,
        Guid recipeId,
        DateOnly from,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept
                    .Where(k => k.Key.Household == householdId)
                    .SelectMany(k => k.Value.Meals)
                    .Where(m => m.RecipeId == recipeId && m.Day >= from)
                    .Select(m => (DateOnly?)m.Day)
                    .Min()
            );
    }

    public Task<IReadOnlyList<WeekPlan>> ListAsync(
        Guid householdId,
        DateOnly firstMonday,
        DateOnly lastMonday,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<WeekPlan>>([
                .. _kept
                    .Where(k =>
                        k.Key.Household == householdId
                        && k.Key.Monday >= firstMonday
                        && k.Key.Monday <= lastMonday
                        && k.Value.Meals.Count > 0
                    )
                    .Select(k => k.Value)
                    .OrderBy(plan => plan.Monday),
            ]);
    }
}
