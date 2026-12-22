namespace KungFood.Contracts;

/// <summary>Asks to delete a suspended household.</summary>
/// <param name="Name">The household's name, exactly as it is, to confirm.</param>
public sealed record AdminHouseholdDeletionRequest(string Name);
