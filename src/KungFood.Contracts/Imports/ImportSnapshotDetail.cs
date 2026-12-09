namespace KungFood.Contracts;

/// <summary>The raw page kept for an import. Its bytes are never served.</summary>
/// <param name="FinalUrl">The address that answered, after redirects. Null for pasted text.</param>
/// <param name="FetchedAt">When the page was fetched.</param>
/// <param name="Sha256">The lowercase hex SHA-256 of the page's bytes.</param>
/// <param name="ContentType">The page's media type, without parameters.</param>
/// <param name="SizeBytes">The number of bytes kept.</param>
public sealed record ImportSnapshotDetail(
    string? FinalUrl,
    DateTimeOffset FetchedAt,
    string Sha256,
    string ContentType,
    long SizeBytes
);
