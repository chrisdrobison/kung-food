namespace KungFood.Domain.Storage;

/// <summary>What a household's stored blob is for, as the ledger records it.</summary>
public enum BlobKind
{
    /// <summary>A recipe photo's original or variant, a photo copied from a shared cookbook, or one restored from an archive.</summary>
    Photo,

    /// <summary>An uploaded file, a saved page, or an image kept during an import.</summary>
    Import,

    /// <summary>An uploaded archive waiting to be restored.</summary>
    Archive,

    /// <summary>A blob the backfill found with no record of what it is for.</summary>
    Unknown,
}
