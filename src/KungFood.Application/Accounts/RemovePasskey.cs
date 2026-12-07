namespace KungFood.Application.Accounts;

/// <summary>Removes one passkey from an account.</summary>
public sealed record RemovePasskey(Guid AccountId, byte[] CredentialId);
