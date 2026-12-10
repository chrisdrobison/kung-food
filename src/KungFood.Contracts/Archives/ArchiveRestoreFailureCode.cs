using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Why an archive was not brought in. Clients branch on this, never on the message.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ArchiveRestoreFailureCode
{
    /// <summary>The file has no bytes.</summary>
    Empty,

    /// <summary>The file is larger than 100 MB.</summary>
    TooLarge,

    /// <summary>The file is not a zip, or its directory is damaged.</summary>
    NotAZip,

    /// <summary>A zip, but not one that Download everything made.</summary>
    NotAKungFoodArchive,

    /// <summary>More than 10,000 files in the zip.</summary>
    TooManyEntries,

    /// <summary>A file in the zip is larger than 20 MB once unpacked.</summary>
    EntryTooLarge,

    /// <summary>The zip is larger than 256 MB once unpacked.</summary>
    TooMuchData,

    /// <summary>A file in the zip unpacks to far more than its size in the zip.</summary>
    TooCompressed,

    /// <summary>A file's path leads outside the archive or is not a plain path.</summary>
    UnsafeEntryName,

    /// <summary>Two files of the archive's layout have the same name.</summary>
    DuplicateEntry,

    /// <summary>The archive could not be read all the way through for a reason of ours.</summary>
    Unexpected,
}
