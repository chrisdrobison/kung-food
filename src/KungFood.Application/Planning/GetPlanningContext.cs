using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>Reads what the planner weighs for the week that starts on <paramref name="Monday"/>, from <paramref name="Today"/> on.</summary>
public sealed record GetPlanningContext(Caller Caller, DateOnly Monday, DateOnly Today)
    : IHouseholdScoped;
