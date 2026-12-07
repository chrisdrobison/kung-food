using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Finds the account that owns a passkey.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record FindAccountByPasskey(byte[] CredentialId);
