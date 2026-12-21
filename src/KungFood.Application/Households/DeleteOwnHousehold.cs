using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>An owner deletes the caller's household. Answers <c>Result</c>, checking in order and writing nothing until all hold: <c>SignInAgain</c> when the sign-in is not recent, <c>NoSuchHousehold</c>, <c>NotAnOwner</c>, <c>HouseholdNameMismatch</c> unless <paramref name="Name"/> is the household's name exactly. Then, in one transaction, the household is marked suspended and deleting, every other member gets a notice, and <c>DeleteHouseholdData</c> is sent with the owner as the actor. Asking again for a household already being deleted sends the job again and writes no notice.</summary>
/// <param name="Caller">The owner asking.</param>
/// <param name="Name">The household's name, typed by the owner.</param>
/// <param name="SignedInAt">When the session of the caller was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteOwnHousehold(Caller Caller, string Name, DateTimeOffset? SignedInAt)
    : IHouseholdScoped;
