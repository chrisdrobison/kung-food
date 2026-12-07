using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>Reads the caller's household with its members.</summary>
public sealed record GetHousehold(Caller Caller) : IHouseholdScoped;
