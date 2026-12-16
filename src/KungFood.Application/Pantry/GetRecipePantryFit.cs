using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Reads what the pantry says of one recipe of the caller's household, line by line. Changes nothing.</summary>
public sealed record GetRecipePantryFit(Caller Caller, Guid RecipeId) : IHouseholdScoped;
