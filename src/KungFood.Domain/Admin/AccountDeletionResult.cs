namespace KungFood.Domain.Admin;

/// <summary>What deleting an account did.</summary>
/// <param name="Change"><see cref="AdminActionResult.Changed"/> when the account was deleted; otherwise why not, and the rest is empty.</param>
/// <param name="HouseholdIds">The households marked as being deleted because the account was their only member.</param>
/// <param name="ActorEmail">The email of the account that asked, kept for the entries the jobs write after that account may be gone.</param>
public sealed record AccountDeletionResult(
    AdminActionResult Change,
    IReadOnlyList<Guid> HouseholdIds,
    string ActorEmail
);
