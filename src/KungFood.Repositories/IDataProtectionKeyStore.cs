namespace KungFood.Repositories;

/// <summary>Where the host keeps the keys of its data protection between restarts. Each key arrives sealed and is never opened here.</summary>
public interface IDataProtectionKeyStore
{
    /// <summary>Every kept key as the host handed it over, oldest first.</summary>
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps the key under its name; a name that is kept already changes nothing.</summary>
    Task KeepAsync(string name, string xml, CancellationToken cancellationToken = default);
}
