namespace KungFood.Domain.Imports;

/// <summary>A page as the site served it.</summary>
/// <param name="Content">The body bytes, after any transfer decoding.</param>
/// <param name="FinalUrl">The address that answered, after redirects.</param>
/// <param name="ContentType">The media type, without parameters.</param>
/// <param name="Charset">The charset the site named in its content type, or null when it named none.</param>
public sealed record FetchedPage(
    byte[] Content,
    Uri FinalUrl,
    string ContentType,
    string? Charset = null
);
