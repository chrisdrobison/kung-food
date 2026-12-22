namespace KungFood.Domain.Imports;

/// <summary>Which structured data of a page an extracted recipe was read from.</summary>
public enum ExtractionSource
{
    JsonLd,
    Microdata,

    /// <summary>The page had no structured recipe; its readable text was read by a model.</summary>
    PageText,

    /// <summary>The recipe was pasted as text and read from its headings.</summary>
    PastedText,

    /// <summary>The recipe was in an uploaded PDF or Word file, whose text was read from its headings.</summary>
    DocumentText,

    /// <summary>The recipe was in a scanned PDF, a photo or the pictures of a Word file, and a model read it.</summary>
    ImageRead,

    /// <summary>The recipe was in a Paprika export file, whose fields a person had already separated; no model read it.</summary>
    PaprikaFile,

    /// <summary>The recipe was written by a member's assistant through an access token; no page or file was read.</summary>
    AssistantSaved,
}
