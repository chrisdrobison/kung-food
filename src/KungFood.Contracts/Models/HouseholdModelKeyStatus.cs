namespace KungFood.Contracts;

/// <summary>Whether the household keeps a model key of its own.</summary>
/// <param name="Key">What is kept of it, or null when there is none.</param>
public sealed record HouseholdModelKeyStatus(HouseholdModelKeyDetail? Key);
