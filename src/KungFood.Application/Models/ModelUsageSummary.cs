namespace KungFood.Application.Models;

public sealed record ModelUsageSummary(
    decimal SpentUsd,
    decimal CapUsd,
    int Calls,
    DateTimeOffset MonthStart,
    DateTimeOffset MonthEnd,
    bool ModelConfigured,
    bool BudgetSpent,
    bool ServerPaused
);
