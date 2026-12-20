namespace KungFood.Application.Admin;

/// <summary>Asks to delete a suspended household and everything in it. Answers <c>Result</c>: <c>SignInAgain</c> when the sign-in is not recent, <c>NoSuchHousehold</c> for an unknown household, <c>HouseholdNotSuspended</c> unless it is suspended, <c>HouseholdNameMismatch</c> unless <paramref name="Name"/> is its name exactly. Otherwise the household is marked as being deleted and <see cref="DeleteHouseholdData"/> is sent; asking again for a household already being deleted sends the job again and changes nothing else. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin asking.</param>
/// <param name="HouseholdId">The household to delete.</param>
/// <param name="Name">The household's name, typed by the admin.</param>
/// <param name="SignedInAt">When the session of <paramref name="AdminId"/> was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteHousehold(
    Guid AdminId,
    Guid HouseholdId,
    string Name,
    DateTimeOffset? SignedInAt
);
