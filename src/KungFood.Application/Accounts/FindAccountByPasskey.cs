namespace KungFood.Application.Accounts;

/// <summary>Finds the account that owns a passkey.</summary>
public sealed record FindAccountByPasskey(byte[] CredentialId);
