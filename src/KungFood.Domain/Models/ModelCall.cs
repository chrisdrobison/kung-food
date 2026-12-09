namespace KungFood.Domain.Models;

/// <summary>One call that used tokens, as it is recorded against a household.</summary>
public sealed record ModelCall(
    Guid Id,
    ModelCapability Capability,
    string Model,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd,
    DateTimeOffset At,
    Guid CalledBy
);
