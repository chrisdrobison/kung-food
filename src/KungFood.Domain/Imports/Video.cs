namespace KungFood.Domain.Imports;

/// <summary>Holds what was read of one video. An import stores it as its snapshot.</summary>
public sealed record Video(
    string Id,
    string Title,
    string? Channel,
    string Description,
    string? Transcript,
    string? ImageUrl
);
