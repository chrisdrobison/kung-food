namespace KungFood.Application.Storage;

/// <summary>Adds a ledger row, of kind Unknown, for every object in the bucket that has none. Run by the server above every household; safe to run again.</summary>
public sealed record BackfillStoredBlobs;
