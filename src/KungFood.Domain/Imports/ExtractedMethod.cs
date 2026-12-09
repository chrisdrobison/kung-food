namespace KungFood.Domain.Imports;

/// <summary>Which structured data of a page an extracted recipe was read from.</summary>
public enum ExtractedMethod
{
    JsonLd,
    Microdata,

    /// <summary>The page had no structured recipe; its readable text was read by a model.</summary>
    PageText,

    /// <summary>The recipe was pasted as text and read from its headings.</summary>
    PastedText,

    /// <summary>The recipe was in an uploaded PDF or Word file, whose text was read from its headings.</summary>
    DocumentText,
}
