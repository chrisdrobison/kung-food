namespace KungFood.Application.Accounts;

public sealed record GetPasskey(Guid AccountId, byte[] CredentialId);
