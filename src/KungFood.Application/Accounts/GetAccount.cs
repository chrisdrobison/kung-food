using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Reads one account.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record GetAccount(Guid Id);
