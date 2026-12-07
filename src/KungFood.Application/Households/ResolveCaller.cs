using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>Turns a signed-in account and the household it asks to act in into a <see cref="Caller"/>, if it is a member.</summary>
public sealed record ResolveCaller(Guid AccountId, Guid HouseholdId);
