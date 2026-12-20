using KungFood.Application.Models;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Models;

[WolverineHandler]
public static class ModelsHandlers
{
    public static async Task<ModelUsageSummary> Handle(
        GetModelUsage query,
        IModelUsageRepository usage,
        ModelBudgets budgets,
        IModelCeilingRepository ceilings,
        IModelGateway gateway,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var budget = await budgets.ForHouseholdAsync(query.Caller.HouseholdId, cancellationToken);
        var month = new UsageMonth(clock.GetUtcNow());
        var spend = await usage.SpendAsync(query.Caller.HouseholdId, month, cancellationToken);
        var paused =
            await ceilings.SavedAsync(cancellationToken) is { } saved
            && new ModelCeiling(saved).IsReached(
                await ceilings.SpendAsync(month, cancellationToken)
            );
        return new ModelUsageSummary(
            spend.CostUsd,
            budget.MonthlyCapUsd,
            spend.Calls,
            month.Start,
            month.End,
            gateway.IsConfigured,
            budget.IsSpent(spend.CostUsd),
            paused
        );
    }
}
