using KungFood.Domain.Models;

namespace KungFood.PlannerModelEvaluation;

/// <summary>What one gateway call came to. Tokens are 0 when the model was unavailable, since the gateway reports none then.</summary>
public sealed record CallRecord(
    string Outcome,
    string? Reason,
    string? Model,
    long LatencyMs,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd
)
{
    public static CallRecord Of<T>(ModelOutcome<T> outcome, long latencyMs) =>
        new(
            outcome.Kind.ToString(),
            outcome.Reason,
            outcome.Usage?.Model,
            latencyMs,
            outcome.Usage?.InputTokens ?? 0,
            outcome.Usage?.OutputTokens ?? 0,
            outcome.Usage?.CostUsd ?? 0m
        );
}
