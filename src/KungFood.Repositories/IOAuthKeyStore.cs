namespace KungFood.Repositories;

/// <summary>Where the authorization server keeps its signing key between restarts. The key arrives sealed and is never opened here.</summary>
public interface IOAuthKeyStore
{
    /// <summary>The sealed key, or null before the first one is kept.</summary>
    Task<byte[]?> FindAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps the key unless one is kept; two hosts starting together end up with the same one. Returns the key that is kept.</summary>
    Task<byte[]> KeepAsync(byte[] sealedKey, CancellationToken cancellationToken = default);
}
