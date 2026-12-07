using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Lists everyone who eats in the caller's household: its members and the eaters with no login.</summary>
public sealed record ListEaters(Caller Caller) : IHouseholdScoped;
