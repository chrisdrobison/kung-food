namespace KungFood.Domain.Accounts;

/// <summary>A WebAuthn credential an account signs in with: what must be remembered to verify it again.</summary>
/// <param name="SignCount">The authenticator's signature counter as last seen.</param>
/// <param name="Transports">How the authenticator can be reached, as the browser reported them.</param>
/// <param name="AttestationObject">As received when the passkey was registered.</param>
/// <param name="ClientDataJson">As received when the passkey was registered.</param>
public sealed record Passkey(
    byte[] CredentialId,
    byte[] PublicKey,
    uint SignCount,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Transports,
    bool IsUserVerified,
    bool IsBackupEligible,
    bool IsBackedUp,
    byte[] AttestationObject,
    byte[] ClientDataJson,
    byte[]? Aaguid = null,
    string? Name = null
);
