using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Reads one passkey of an account.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record GetPasskey(Guid AccountId, byte[] CredentialId);
