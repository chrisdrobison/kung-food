using KungFood.Domain.Blobs;

namespace KungFood.Domain.Imports;

/// <summary>The raw page of an import, kept in the household's blob store so it can be read again.</summary>
/// <param name="Blob">Where the bytes are, in the household's blob store.</param>
/// <param name="FinalUrl">The address that answered, after redirects.</param>
/// <param name="FetchedAt">When the page was fetched.</param>
/// <param name="Sha256">The lowercase hex SHA-256 of the bytes.</param>
/// <param name="ContentType">The media type the site gave, without parameters.</param>
/// <param name="Size">The number of bytes.</param>
public sealed record PageSnapshot(
    BlobId Blob,
    Uri FinalUrl,
    DateTimeOffset FetchedAt,
    string Sha256,
    string ContentType,
    long Size
);
