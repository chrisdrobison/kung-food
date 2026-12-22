namespace KungFood.Domain.Models;

/// <summary>What a model costs, in US dollars per million tokens.</summary>
public sealed record ModelPrice
{
    private const decimal Million = 1_000_000m;

    public ModelPrice(decimal inputPerMillionUsd, decimal outputPerMillionUsd)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputPerMillionUsd);
        ArgumentOutOfRangeException.ThrowIfNegative(outputPerMillionUsd);
        InputPerMillionUsd = inputPerMillionUsd;
        OutputPerMillionUsd = outputPerMillionUsd;
    }

    public decimal InputPerMillionUsd { get; }

    public decimal OutputPerMillionUsd { get; }

    /// <summary>The exact cost of a call, never rounded.</summary>
    public decimal CalculateCost(long inputTokens, long outputTokens)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputTokens);
        ArgumentOutOfRangeException.ThrowIfNegative(outputTokens);
        return (inputTokens * InputPerMillionUsd + outputTokens * OutputPerMillionUsd) / Million;
    }
}
