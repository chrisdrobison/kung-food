namespace KungFood.Domain.Imports;

/// <summary>A household's attempt to bring a recipe in from a web address or from pasted text, whose snapshot is the text and which has no <paramref name="SourceUrl"/>. <paramref name="Text"/> is read from that snapshot for a drafted pasted-text import and is never stored on the row. <paramref name="RecipeId"/> is the recipe a member saved from its draft, once saved. <paramref name="UndoneAt"/> and <paramref name="UndoneBy"/> say when and by whom a saved import was undone; an undone import keeps no snapshot, draft or recipe id.</summary>
public sealed record Import(
    Guid Id,
    Uri? SourceUrl,
    ImportStatus Status,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    ImportFailure? Failure,
    PageSnapshot? Snapshot,
    ImportDraft? Draft = null,
    Guid? RecipeId = null,
    DateTimeOffset? UndoneAt = null,
    Guid? UndoneBy = null,
    ImportSourceKind Kind = ImportSourceKind.Url,
    string? Text = null
);
