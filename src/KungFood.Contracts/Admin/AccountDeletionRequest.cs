namespace KungFood.Contracts;

/// <summary>Asks to delete an account.</summary>
/// <param name="Email">The account's email, to confirm. Spaces round it and capital letters do not matter.</param>
public sealed record AccountDeletionRequest(string Email);
