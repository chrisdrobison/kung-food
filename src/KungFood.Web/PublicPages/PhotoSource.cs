namespace KungFood.Web.PublicPages;

/// <summary>One format of a photo: its MIME type and its <c>srcset</c>.</summary>
public sealed record PhotoSource(string Type, string SrcSet);
