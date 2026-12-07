namespace KungFood.Application.Accounts;

/// <summary>Reads one passkey of an account.</summary>
public sealed record GetPasskey(Guid AccountId, byte[] CredentialId);
