namespace KungFood.Application.OAuth;

/// <summary>Keeps a sealed signing key unless one is kept already; either way the answer is the key that is kept.</summary>
public sealed record KeepOAuthSigningKey(byte[] Sealed);
