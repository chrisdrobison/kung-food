using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Reads what the pantry says of every recipe of the caller's household that has ingredient lines. <paramref name="Today"/> is the
/// caller's own date, which says what is due soon. Changes nothing.
/// </summary>
public sealed record ListRecipePantryFits(Caller Caller, DateOnly Today) : IHouseholdScoped;
