namespace KungFood.Domain.Models;

/// <summary>The budgets that were saved for a household: its own, and the server's default. Null is never saved.</summary>
public sealed record StoredModelBudgets(decimal? Own, decimal? Default);
