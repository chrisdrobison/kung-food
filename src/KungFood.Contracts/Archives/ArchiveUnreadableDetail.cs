namespace KungFood.Contracts;

/// <summary>A file of the archive that could not be brought in.</summary>
/// <param name="File">The file's path in the archive.</param>
/// <param name="Reason">A sentence a person can read.</param>
public sealed record ArchiveUnreadableDetail(string File, string Reason);
