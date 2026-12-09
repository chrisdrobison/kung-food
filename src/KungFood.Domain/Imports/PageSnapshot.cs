using KungFood.Domain.Blobs;

namespace KungFood.Domain.Imports;

/// <summary>The raw page of an import, kept in the household's blob store so it can be read again.</summary>
/// <param name="Blob">Where the bytes are, in the household's blob store.</param>
/// <param name="FinalUrl">The address that answered, after redirects. Null for pasted text.</param>
/// <param name="FetchedAt">When the page was fetched.</param>
/// <param name="Sha256">The lowercase hex SHA-256 of the bytes.</param>
/// <param name="ContentType">The media type the site gave, without parameters.</param>
/// <param name="Size">The number of bytes.</param>
/// <param name="Charset">The charset the site named in its content type, or null when it named none (every snapshot kept before this was recorded).</param>
public sealed record PageSnapshot(
    BlobId Blob,
    Uri? FinalUrl,
    DateTimeOffset FetchedAt,
    string Sha256,
    string ContentType,
    long Size,
    string? Charset = null
);
