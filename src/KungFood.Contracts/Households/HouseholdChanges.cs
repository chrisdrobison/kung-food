namespace KungFood.Contracts;

/// <summary>What a household becomes.</summary>
/// <param name="Name">What the household is called, at most 100 characters once trimmed.</param>
public sealed record HouseholdChanges(string? Name);
