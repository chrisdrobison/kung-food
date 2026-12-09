namespace KungFood.Domain.Imports;

/// <summary>Where an import's recipe comes from: a web page at an address, text a member pasted, or a file a member uploaded.</summary>
public enum ImportSourceKind
{
    Url,
    Text,
    File,
}
