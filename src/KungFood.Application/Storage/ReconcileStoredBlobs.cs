namespace KungFood.Application.Storage;

/// <summary>Compares the bucket with the ledger and reports the objects with no row and the rows with no object. Deletes nothing and changes no row.</summary>
public sealed record ReconcileStoredBlobs;
