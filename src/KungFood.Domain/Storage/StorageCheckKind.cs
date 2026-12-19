namespace KungFood.Domain.Storage;

public enum StorageCheckKind
{
    /// <summary>Adds a ledger row for every object that has none.</summary>
    Backfill,

    /// <summary>Compares the bucket with the ledger and reports what differs.</summary>
    Reconcile,
}
