namespace KungFood.Application.Admin;

/// <summary>Suspends a household: members and outsiders lose access until it is resumed.</summary>
/// <param name="HouseholdId">The household to suspend.</param>
public sealed record SuspendHousehold(Guid AdminId, Guid HouseholdId);
