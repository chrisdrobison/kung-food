namespace KungFood.Domain.Models;

/// <summary>What one call used: the model it ran on, the tokens in and out, and the price they were counted at.</summary>
public sealed record ModelUsage(string Model, long InputTokens, long OutputTokens, ModelPrice Price)
{
    public decimal CostUsd => Price.CalculateCost(InputTokens, OutputTokens);
}
