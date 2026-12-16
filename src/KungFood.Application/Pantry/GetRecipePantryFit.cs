using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Reads what the pantry says of one recipe of the caller's household, line by line. <paramref name="Today"/> is the caller's own
/// date, which says what is due soon. Changes nothing.
/// </summary>
public sealed record GetRecipePantryFit(Caller Caller, Guid RecipeId, DateOnly Today)
    : IHouseholdScoped;
