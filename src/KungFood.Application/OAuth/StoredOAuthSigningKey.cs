namespace KungFood.Application.OAuth;

/// <summary>The sealed signing key that is kept, or none yet.</summary>
public sealed record StoredOAuthSigningKey(byte[]? Sealed);
