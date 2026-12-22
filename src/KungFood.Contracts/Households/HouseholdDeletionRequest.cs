namespace KungFood.Contracts;

/// <summary>Asks to delete the household.</summary>
/// <param name="Name">The household's name, to confirm, letter for letter and case included.</param>
public sealed record HouseholdDeletionRequest(string Name);
