using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>Asks the first day on or after <paramref name="From"/> (the caller's own date) on which the household plans a recipe.</summary>
public sealed record GetNextPlannedDay(Caller Caller, Guid RecipeId, DateOnly From)
    : IHouseholdScoped;
