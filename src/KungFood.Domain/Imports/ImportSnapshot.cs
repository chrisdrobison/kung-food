using KungFood.Domain.Blobs;

namespace KungFood.Domain.Imports;

/// <summary>What was imported, as it came, kept in the household's blob store so it can be read again.</summary>
/// <param name="FinalUrl">The address that answered, after redirects; null for pasted text and files.</param>
/// <param name="Sha256">The lowercase hex SHA-256 of the bytes.</param>
/// <param name="Size">The number of bytes.</param>
/// <param name="Charset">The charset the site named in its content type, or null when it named none.</param>
public sealed record ImportSnapshot(
    BlobId Blob,
    Uri? FinalUrl,
    DateTimeOffset FetchedAt,
    string Sha256,
    string ContentType,
    long Size,
    string? Charset = null
);
