namespace KungFood.Domain.Storage;

public enum StorageFindingKind
{
    /// <summary>An object in the bucket with no ledger row.</summary>
    Unrecorded,

    /// <summary>A ledger row with no object in the bucket.</summary>
    Missing,
}
