namespace KungFood.Domain.Archives;

/// <summary>A file of the archive that could not be brought in, and why in a plain sentence.</summary>
public sealed record ArchiveUnreadable(string File, string Reason);
