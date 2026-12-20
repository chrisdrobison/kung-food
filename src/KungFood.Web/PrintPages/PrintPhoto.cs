namespace KungFood.Web.PrintPages;

/// <summary>A recipe's photo on a print page: the one image and its size, which keeps the page from jumping.</summary>
public sealed record PrintPhoto(string Src, int Width, int Height);
