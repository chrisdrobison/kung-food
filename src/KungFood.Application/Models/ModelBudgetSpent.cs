using FluentResults;

namespace KungFood.Application.Models;

public sealed class ModelBudgetSpent(decimal spentUsd, decimal capUsd)
    : Error($"the household has spent ${spentUsd} of its ${capUsd} model budget this month")
{
    public decimal SpentUsd { get; } = spentUsd;

    public decimal CapUsd { get; } = capUsd;
}
