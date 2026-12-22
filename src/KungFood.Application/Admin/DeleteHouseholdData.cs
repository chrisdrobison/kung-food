namespace KungFood.Application.Admin;

/// <summary>The job that deletes a household's blobs, then its rows. Safe to run again.</summary>
/// <param name="AdminEmail">The admin's email, recorded in Activity; looked up when null.</param>
public sealed record DeleteHouseholdData(Guid HouseholdId, Guid AdminId, string? AdminEmail = null);
