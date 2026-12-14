namespace KungFood.Domain.Imports;

/// <summary>The kinds of uploaded file an import can read text from.</summary>
public enum ImportFileKind
{
    Pdf,
    Docx,

    /// <summary>A photo or a scan saved as a picture: read by a model, never by code.</summary>
    Jpeg,
    Png,

    /// <summary>HEIC or HEIF, the format of an iPhone photo.</summary>
    Heic,

    /// <summary>A Paprika export: a zip of recipes whose fields are already separated. Read by code, never by a model.</summary>
    Paprika,
}
