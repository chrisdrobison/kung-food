using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where an import stands.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportState
{
    /// <summary>Recorded and waiting for the page to be fetched.</summary>
    Queued,

    /// <summary>The page was fetched and a snapshot of it is kept; the draft is not built yet.</summary>
    Fetched,

    /// <summary>A draft was read from the page and is in the import's draft.</summary>
    Drafted,

    /// <summary>The page could not be fetched or read; the import's failure says why.</summary>
    Failed,

    /// <summary>A recipe was saved from the draft; the import's recipe id says which.</summary>
    Saved,

    /// <summary>The recipe saved from the import was deleted: the recipe and the saved page were removed, and the import's recipe-deleted time says when.</summary>
    RecipeDeleted,
}
