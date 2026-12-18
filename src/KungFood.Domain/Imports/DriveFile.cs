namespace KungFood.Domain.Imports;

/// <summary>A file read from Google Drive.</summary>
/// <param name="Name">The file's name in Drive. A Google Doc's name carries <c>.docx</c> because it was exported as one.</param>
/// <param name="Content">The file's bytes.</param>
public sealed record DriveFile(string Name, byte[] Content);
