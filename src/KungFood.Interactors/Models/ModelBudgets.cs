using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Interactors.Models;

/// <summary>
/// The monthly budget a household has: its own, else the server's saved default, else the configured one.
/// Read on every ask, so a change is in force on the next call.
/// </summary>
public sealed class ModelBudgets(IModelBudgetRepository stored, ModelBudget configured)
{
    public async Task<ModelBudget> GetHouseholdBudgetAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var saved = await stored.GetForHouseholdAsync(householdId, cancellationToken);
        return (saved.Own ?? saved.Default) is { } usd ? new ModelBudget(usd) : configured;
    }

    public async Task<ModelBudget> GetDefaultBudgetAsync(
        CancellationToken cancellationToken = default
    ) =>
        await stored.FindSavedDefaultAsync(cancellationToken) is { } usd
            ? new ModelBudget(usd)
            : configured;
}
