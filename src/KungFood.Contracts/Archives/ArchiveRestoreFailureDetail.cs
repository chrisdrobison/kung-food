namespace KungFood.Contracts;

/// <summary>Why an archive was not brought in.</summary>
/// <param name="Code">The reason, for a client to branch on.</param>
/// <param name="Message">A sentence a person can read.</param>
public sealed record ArchiveRestoreFailureDetail(ArchiveRestoreFailureCode Code, string Message);
