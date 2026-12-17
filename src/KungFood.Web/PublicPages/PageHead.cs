namespace KungFood.Web.PublicPages;

/// <summary>What the head of a page says about it. Without a <paramref name="Url"/> the page is not a page of ours to preview.</summary>
/// <param name="Image">The picture a link preview shows; null when the page has none.</param>
/// <param name="JsonLd">Schema.org JSON-LD from the writer, already escaped for a script; null when the page has none.</param>
public sealed record PageHead(
    string Title,
    string? Description,
    string? Url,
    string? Type,
    PreviewImage? Image,
    string? JsonLd
);
