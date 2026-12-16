using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Reads what the pantry says of every recipe of the caller's household that has ingredient lines. Changes nothing.</summary>
public sealed record GetRecipePantryFits(Caller Caller) : IHouseholdScoped;
