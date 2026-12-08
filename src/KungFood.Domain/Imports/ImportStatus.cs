namespace KungFood.Domain.Imports;

/// <summary>Where an import stands. Fetched and failed are final.</summary>
public enum ImportStatus
{
    /// <summary>Recorded and waiting for the page to be fetched.</summary>
    Queued,

    /// <summary>The page was fetched and its snapshot is kept.</summary>
    Fetched,

    /// <summary>The page could not be fetched; <see cref="Import.Failure"/> says why.</summary>
    Failed,
}
