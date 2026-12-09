namespace KungFood.Domain.Imports;

/// <summary>An image as the site served it.</summary>
/// <param name="Content">The body bytes, after any transfer decoding.</param>
/// <param name="FinalUrl">The address that answered, after redirects.</param>
/// <param name="ContentType">The media type the site gave, without parameters; null when it gave none.</param>
public sealed record FetchedImage(byte[] Content, Uri FinalUrl, string? ContentType);
