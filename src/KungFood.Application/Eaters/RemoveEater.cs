using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Removes an eater with no login from the caller's household.</summary>
public sealed record RemoveEater(Caller Caller, Guid EaterId) : IHouseholdScoped;
