namespace KungFood.Application.Admin;

/// <summary>Marks a suspended household as being deleted and sends DeleteHouseholdData.</summary>
/// <param name="HouseholdId">The household to delete.</param>
/// <param name="Name">The household's name, typed by the admin.</param>
/// <param name="SignedInAt">When the session of <paramref name="AdminId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteSuspendedHousehold(
    Guid AdminId,
    Guid HouseholdId,
    string Name,
    DateTimeOffset? SignedInAt
);
