using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Removes one passkey from an account.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record RemovePasskey(Guid AccountId, byte[] CredentialId);
