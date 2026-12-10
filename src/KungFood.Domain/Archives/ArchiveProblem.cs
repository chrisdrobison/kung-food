namespace KungFood.Domain.Archives;

/// <summary>Why an archive was not brought in. The sentence a person reads is made at the edge.</summary>
public enum ArchiveProblem
{
    /// <summary>The upload has no bytes.</summary>
    Empty,

    /// <summary>The upload is larger than <see cref="ArchiveRules.UploadMaxBytes"/>.</summary>
    TooLarge,

    /// <summary>The upload is not a zip file, or its directory is damaged.</summary>
    NotAZip,

    /// <summary>A zip, but with no readable <c>manifest.json</c> of a Kung Food archive.</summary>
    NotAKungFoodArchive,

    /// <summary>More than <see cref="ArchiveRules.EntryCountMax"/> entries.</summary>
    TooManyEntries,

    /// <summary>An entry is larger than <see cref="ArchiveRules.EntryMaxBytes"/> once unpacked.</summary>
    EntryTooLarge,

    /// <summary>The entries are larger together than <see cref="ArchiveRules.TotalMaxBytes"/> once unpacked.</summary>
    TooMuchData,

    /// <summary>An entry unpacks to far more than its compressed size.</summary>
    TooCompressed,

    /// <summary>An entry's name is an absolute path, climbs out with <c>..</c>, or is not a plain path.</summary>
    UnsafeEntryName,

    /// <summary>Two entries of the layout have the same name.</summary>
    DuplicateEntry,

    /// <summary>The archive could not be read for a reason of ours.</summary>
    Unexpected,
}
