namespace KungFood.Web.PublicPages;

/// <summary>The picture of a link preview: its absolute address and its size in pixels.</summary>
public sealed record PreviewImage(string Url, int Width, int Height);
