namespace KungFood.Contracts;

/// <summary>What deleting an account would delete besides the account.</summary>
/// <param name="Households">The names of the households the account is the only member of, which are deleted with it.</param>
public sealed record AccountDeletionPreview(IReadOnlyList<string> Households);
