namespace KungFood.Application.Admin;

/// <summary>The job that deletes a household being deleted: its blobs, then its rows and the Activity entry in one transaction. Safe to run again; it does nothing for a household that is gone.</summary>
/// <param name="HouseholdId">The household being deleted.</param>
/// <param name="AdminId">The admin who asked, recorded in Activity.</param>
/// <param name="AdminEmail">Their email, for when their account is gone by the time the job runs; null in a job sent before it was kept, which looks the email up.</param>
public sealed record DeleteHouseholdData(Guid HouseholdId, Guid AdminId, string? AdminEmail = null);
