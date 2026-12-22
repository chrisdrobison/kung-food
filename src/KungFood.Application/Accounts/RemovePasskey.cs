namespace KungFood.Application.Accounts;

public sealed record RemovePasskey(Guid AccountId, byte[] CredentialId);
