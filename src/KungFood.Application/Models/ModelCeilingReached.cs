using FluentResults;

namespace KungFood.Application.Models;

public sealed class ModelCeilingReached(decimal spentUsd, decimal ceilingUsd)
    : Error(
        $"every household together has spent ${spentUsd} of the server's ${ceilingUsd} model ceiling this month"
    )
{
    public decimal SpentUsd { get; } = spentUsd;

    public decimal CeilingUsd { get; } = ceilingUsd;
}
