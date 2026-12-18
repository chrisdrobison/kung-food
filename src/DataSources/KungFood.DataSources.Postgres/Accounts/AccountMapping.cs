namespace KungFood.DataSources.Postgres.Accounts;

internal static class AccountMapping
{
    public static Domain.Accounts.Account ToDomain(this Account row) =>
        new(row.Id, row.Email, row.DisplayName);

    public static Domain.Accounts.Passkey ToDomain(this Passkey row) =>
        new(
            row.CredentialId,
            row.PublicKey,
            checked((uint)row.SignCount),
            row.CreatedAt,
            row.Transports,
            row.IsUserVerified,
            row.IsBackupEligible,
            row.IsBackedUp,
            row.AttestationObject,
            row.ClientDataJson,
            row.Aaguid,
            row.Name
        );

    public static Domain.Accounts.StoredPassword ToDomain(this AccountPassword row) =>
        new(row.Hash, row.SetAt, row.WrongAttempts, row.LockedUntil);

    public static Domain.Accounts.ExternalLogin ToDomain(this ExternalLogin row) =>
        new(row.Provider, row.Subject, row.LinkedAt);

    public static ExternalLogin ToRow(this Domain.Accounts.ExternalLogin login, Guid accountId) =>
        new()
        {
            Provider = login.Provider,
            Subject = login.Subject,
            AccountId = accountId,
            LinkedAt = login.LinkedAt,
        };

    public static Passkey ToRow(this Domain.Accounts.Passkey passkey, Guid accountId) =>
        new()
        {
            CredentialId = passkey.CredentialId,
            AccountId = accountId,
            PublicKey = passkey.PublicKey,
            SignCount = passkey.SignCount,
            CreatedAt = passkey.CreatedAt,
            Transports = [.. passkey.Transports],
            IsUserVerified = passkey.IsUserVerified,
            IsBackupEligible = passkey.IsBackupEligible,
            IsBackedUp = passkey.IsBackedUp,
            AttestationObject = passkey.AttestationObject,
            ClientDataJson = passkey.ClientDataJson,
            Aaguid = passkey.Aaguid,
            Name = passkey.Name,
        };
}
