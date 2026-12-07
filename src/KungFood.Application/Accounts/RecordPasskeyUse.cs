using KungFood.Domain.Accounts;
using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Keeps the state a passkey is in after a sign-in: its sign count, flags and name.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record RecordPasskeyUse(Guid AccountId, Passkey Passkey);
