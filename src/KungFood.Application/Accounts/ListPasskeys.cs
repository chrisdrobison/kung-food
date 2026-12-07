using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Lists the passkeys of one account.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record ListPasskeys(Guid AccountId);
