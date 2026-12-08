using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where an import stands.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportState
{
    /// <summary>Recorded and waiting for the page to be fetched.</summary>
    Queued,

    /// <summary>The page was fetched and a snapshot of it is kept.</summary>
    Fetched,

    /// <summary>The page could not be fetched; the import's failure says why.</summary>
    Failed,
}
