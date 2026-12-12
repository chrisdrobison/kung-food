using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where a recipe came from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RecipeSourceKind
{
    /// <summary>A web page at an address.</summary>
    Url,

    /// <summary>Text a member pasted.</summary>
    Text,

    /// <summary>A PDF or Word file a member uploaded.</summary>
    File,

    /// <summary>An assistant wrote it through an access token.</summary>
    Assistant,
}
