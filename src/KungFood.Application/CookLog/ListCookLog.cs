using KungFood.Domain.Households;

namespace KungFood.Application.CookLog;

/// <summary>Reads the cook log of one recipe in the caller's household, newest first.</summary>
public sealed record ListCookLog(Caller Caller, Guid RecipeId) : IHouseholdScoped;
