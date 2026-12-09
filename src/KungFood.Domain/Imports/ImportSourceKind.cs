namespace KungFood.Domain.Imports;

/// <summary>Where an import's recipe comes from: a web page at an address, or text a member pasted.</summary>
public enum ImportSourceKind
{
    Url,
    Text,
}
