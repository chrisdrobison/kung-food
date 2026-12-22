namespace KungFood.Domain.Imports;

/// <summary>What was read of one video. Kept as the snapshot of its import.</summary>
public sealed record Video(
    string Id,
    string Title,
    string? Channel,
    string Description,
    string? Transcript,
    string? ImageUrl
);
