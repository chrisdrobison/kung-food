namespace KungFood.Domain.Archives;

/// <summary>Where bringing an archive in stands. Done and failed are final.</summary>
public enum ArchiveRestoreStatus
{
    /// <summary>The upload is kept and waits to be read.</summary>
    Queued,

    /// <summary>Its recipes, photos and cookbooks are being added.</summary>
    Running,

    /// <summary>Finished; the summary says what came of it.</summary>
    Done,

    /// <summary>Refused before anything was added; the failure says why.</summary>
    Failed,
}
