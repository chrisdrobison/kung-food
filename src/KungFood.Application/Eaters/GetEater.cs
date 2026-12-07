using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Reads one eater in the caller's household.</summary>
public sealed record GetEater(Caller Caller, Guid EaterId) : IHouseholdScoped;
