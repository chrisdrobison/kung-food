using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>An owner makes a member of the caller's household an owner too. The answer is the household as changed.</summary>
public sealed record MakeOwner(Caller Caller, Guid AccountId) : IHouseholdScoped;
