using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>Turns a signed-in account and the household it asks to act in into a <see cref="Caller"/>, if it is a member.</summary>
[OutsideHousehold("Runs before there is a caller to scope to; it is how a transport gets one.")]
public sealed record ResolveCaller(Guid AccountId, Guid HouseholdId);
