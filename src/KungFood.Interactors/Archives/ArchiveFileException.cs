namespace KungFood.Interactors.Archives;

/// <summary>One file of an archive cannot be brought in. The message is a plain sentence a member can read.</summary>
internal sealed class ArchiveFileException(string reason) : Exception(reason);
