namespace KungFood.Web.PublicPages;

/// <summary>The lines of one drawing on a 160 by 120 ground; each circle is centre x, centre y and radius.</summary>
public sealed record CoverShapes(IReadOnlyList<double[]>? Circles, IReadOnlyList<string> Paths);
