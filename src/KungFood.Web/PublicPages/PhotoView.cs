namespace KungFood.Web.PublicPages;

/// <summary>A photo as a <c>picture</c>: sources by format, each a <c>srcset</c> over the sizes, and the fallback image. <paramref name="Width"/> and <paramref name="Height"/> keep the page from jumping.</summary>
public sealed record PhotoView(
    IReadOnlyList<PhotoSource> Sources,
    string Fallback,
    int Width,
    int Height
);
