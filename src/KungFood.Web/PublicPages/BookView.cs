namespace KungFood.Web.PublicPages;

/// <summary>The cookbook drawn as a book: its name on its colour, over a photo or, without one, a drawn cover.</summary>
public sealed record BookView(string Name, string Colour, PhotoView? Photo, DrawnCover Drawn);
