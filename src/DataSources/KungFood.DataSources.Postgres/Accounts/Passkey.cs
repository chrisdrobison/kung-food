namespace KungFood.DataSources.Postgres.Accounts;

public sealed class Passkey
{
    public byte[] CredentialId { get; set; } = [];

    public Guid AccountId { get; set; }

    public byte[] PublicKey { get; set; } = [];

    public long SignCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string[] Transports { get; set; } = [];

    public bool IsUserVerified { get; set; }

    public bool IsBackupEligible { get; set; }

    public bool IsBackedUp { get; set; }

    public byte[] AttestationObject { get; set; } = [];

    public byte[] ClientDataJson { get; set; } = [];

    public byte[]? Aaguid { get; set; }

    public string? Name { get; set; }
}
