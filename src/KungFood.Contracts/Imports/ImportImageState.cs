using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where the copy of a web page's photo stands.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportImageState
{
    /// <summary>The photo is being fetched in the background; read the import again.</summary>
    Fetching,

    /// <summary>A copy is kept and its preview can be read from the import's image address.</summary>
    Kept,

    /// <summary>No copy was kept; the reason says why.</summary>
    Failed,
}
