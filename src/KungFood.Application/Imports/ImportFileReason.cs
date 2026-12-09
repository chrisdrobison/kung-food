namespace KungFood.Application.Imports;

/// <summary>Why an uploaded file cannot be imported.</summary>
public enum ImportFileReason
{
    /// <summary>The file has no bytes.</summary>
    Empty,

    /// <summary>The file is neither a PDF nor a Word <c>.docx</c> file.</summary>
    NotSupported,

    /// <summary>The file is an old Word <c>.doc</c> file.</summary>
    LegacyWord,
}
