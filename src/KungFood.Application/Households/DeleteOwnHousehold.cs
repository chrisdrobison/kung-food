using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>An owner deletes their household; the other members get a notice.</summary>
/// <param name="Caller">The owner asking.</param>
/// <param name="Name">The household's name, typed by the owner.</param>
/// <param name="SignedInAt">When the session of the caller was made by a sign-in; null when that is unknown.</param>
public sealed record DeleteOwnHousehold(Caller Caller, string Name, DateTimeOffset? SignedInAt)
    : IHouseholdScoped;
