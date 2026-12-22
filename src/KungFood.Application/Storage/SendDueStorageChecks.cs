namespace KungFood.Application.Storage;

/// <summary>Sends whichever storage checks are due: the server sends it at start and every hour.</summary>
public sealed record SendDueStorageChecks;
