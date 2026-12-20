using KungFood.Application.Models;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class ModelUsageMapping
{
    public static ModelUsageDetail ToDetail(this ModelUsageSummary summary) =>
        new(
            summary.ModelConfigured,
            summary.BudgetSpent,
            summary.ServerPaused,
            summary.SpentUsd,
            summary.CapUsd,
            summary.Calls,
            summary.MonthEnd
        );
}
