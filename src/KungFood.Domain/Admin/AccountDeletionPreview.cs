namespace KungFood.Domain.Admin;

/// <summary>What deleting an account would take with it besides the account.</summary>
/// <param name="HouseholdNames">The households the account is the only member of, by name.</param>
public sealed record AccountDeletionPreview(IReadOnlyList<string> HouseholdNames);
