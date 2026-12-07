namespace KungFood.Domain.Blobs;

/// <summary>A file's bytes and what kind of file it is, such as <c>image/jpeg</c>.</summary>
public sealed record Blob(byte[] Content, string ContentType);
