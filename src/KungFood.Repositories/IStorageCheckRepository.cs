using KungFood.Domain.Storage;

namespace KungFood.Repositories;

/// <summary>What each storage check found. The server runs the checks above every household.</summary>
public interface IStorageCheckRepository
{
    Task AddAsync(StorageCheck check, CancellationToken cancellationToken = default);

    /// <summary>When the latest check of this kind ran, or null when none has.</summary>
    Task<DateTimeOffset?> FindLastRunTimeAsync(
        StorageCheckKind kind,
        CancellationToken cancellationToken = default
    );

    /// <summary>The latest check of this kind, or null when none has run.</summary>
    Task<StorageCheck?> FindLatestAsync(
        StorageCheckKind kind,
        CancellationToken cancellationToken = default
    );
}
