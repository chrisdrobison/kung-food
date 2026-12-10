using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where bringing an archive in stands.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ArchiveRestoreState
{
    /// <summary>The upload is kept and waits to be read.</summary>
    Queued,

    /// <summary>Its recipes, photos and cookbooks are being added; the progress says how far.</summary>
    Running,

    /// <summary>Finished; the summary says what was added.</summary>
    Done,

    /// <summary>Refused before anything was added; the failure says why.</summary>
    Failed,
}
