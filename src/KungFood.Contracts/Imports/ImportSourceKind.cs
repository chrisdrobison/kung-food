using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where an import's recipe comes from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportSourceKind
{
    /// <summary>A web page at an address.</summary>
    Url,

    /// <summary>Text a member pasted.</summary>
    Text,

    /// <summary>A PDF or Word file a member uploaded.</summary>
    File,
}
