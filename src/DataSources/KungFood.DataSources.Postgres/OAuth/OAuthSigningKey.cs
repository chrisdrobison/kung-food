namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>The one row that holds the authorization server's signing key, sealed by the host. It belongs to no household.</summary>
public sealed class OAuthSigningKey
{
    public static readonly Guid TheOne = new("5c1a0a8e-3f47-4b0e-9c57-6f0f2d1e7a11");

    public Guid Id { get; set; }

    public byte[] Sealed { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }
}
