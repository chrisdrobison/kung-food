using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>Reads the caller's household's plan for the week that starts on <paramref name="Monday"/>; a week with no plan reads empty.</summary>
public sealed record GetWeekPlan(Caller Caller, DateOnly Monday) : IHouseholdScoped;
