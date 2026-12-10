namespace KungFood.Kitchen;

/// <summary>What a line's words say about the portion that fits: a size, a piece word and the preparations, in the order written.</summary>
internal sealed record LineReading(string? Size, string? Piece, IReadOnlyList<string> Preparations);
