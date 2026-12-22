namespace KungFood.Contracts;

/// <summary>The use-by date to set on a stock.</summary>
/// <param name="UseBy">The day, such as `2026-12-18`, or null to clear it.</param>
public sealed record PantryStockUseByChange(DateOnly? UseBy);
