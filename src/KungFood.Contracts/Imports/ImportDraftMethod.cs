using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Which structured data of the page a draft was read from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportDraftMethod
{
    /// <summary>A schema.org Recipe in a JSON-LD script.</summary>
    JsonLd,

    /// <summary>A schema.org Recipe in microdata attributes.</summary>
    Microdata,

    /// <summary>The page had no recipe data; a model copied the missing parts from its readable text.</summary>
    PageText,

    /// <summary>The recipe was pasted as text and read from its headings.</summary>
    PastedText,

    /// <summary>The recipe was in an uploaded PDF or Word file and was read from the headings in its text.</summary>
    DocumentText,

    /// <summary>The recipe was in a scan or a photo and an AI model read it.</summary>
    ImageRead,

    /// <summary>The recipe was in a Paprika export file and was read from its fields, with no AI model.</summary>
    PaprikaFile,

    /// <summary>An assistant wrote the recipe through an access token. Only a saved recipe has this.</summary>
    AssistantSaved,
}
