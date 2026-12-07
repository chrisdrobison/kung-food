using KungFood.Domain.Eaters;
using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Adds an eater with no login to the caller's household.</summary>
public sealed record AddEater(Caller Caller, string Name, IReadOnlyList<DietaryFlag> DietaryFlags)
    : IHouseholdScoped;
