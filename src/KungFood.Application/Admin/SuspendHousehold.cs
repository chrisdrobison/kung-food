namespace KungFood.Application.Admin;

/// <summary>Suspends a household: its members cannot open it and what it shares with outsiders answers as missing until it is resumed. Nothing is deleted. Answers <c>Result</c>; an unknown household is <c>NoSuchHousehold</c>. A household already suspended changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin suspending it.</param>
/// <param name="HouseholdId">The household to suspend.</param>
public sealed record SuspendHousehold(Guid AdminId, Guid HouseholdId);
