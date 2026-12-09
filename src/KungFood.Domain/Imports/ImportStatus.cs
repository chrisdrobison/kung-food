namespace KungFood.Domain.Imports;

/// <summary>Where an import stands. Drafted and failed can be discarded, and a snapshot can be read again and the draft replaced; waiting for a choice is left by discarding it; saved is final until its recipe is deleted; recipe deleted and discarded are final.</summary>
public enum ImportStatus
{
    /// <summary>Recorded and waiting for the page to be fetched.</summary>
    Queued,

    /// <summary>The page was fetched, or the pasted text kept, and the snapshot is kept; the draft has not been built yet.</summary>
    Fetched,

    /// <summary>A draft was read from the snapshot and is kept.</summary>
    Drafted,

    /// <summary>The page could not be fetched or read; <see cref="Import.Failure"/> says why. The snapshot, if there is one, is kept.</summary>
    Failed,

    /// <summary>The file or text holds several recipes and waits for a member to choose which to import; no draft is built from it. It stays here so more can be chosen later.</summary>
    NeedsChoice,

    /// <summary>A member saved the reviewed draft as a recipe; <see cref="Import.RecipeId"/> says which. An import is saved once.</summary>
    Saved,

    /// <summary>A member deleted the recipe saved from this import: the recipe and the snapshot are gone and only this record, with who deleted it and when, is kept. Final.</summary>
    RecipeDeleted,

    /// <summary>A member discarded an import that was waiting for a choice, waiting for review or failed: its stored snapshot is removed and only this record is kept. Final.</summary>
    Discarded,
}
