namespace KungFood.Domain.Imports;

/// <summary>A household's attempt to bring a recipe in from a web address.</summary>
public sealed record Import(
    Guid Id,
    Uri SourceUrl,
    ImportStatus Status,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    ImportFailure? Failure,
    PageSnapshot? Snapshot,
    ImportDraft? Draft = null
);
