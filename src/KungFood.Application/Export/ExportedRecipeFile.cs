namespace KungFood.Application.Export;

/// <summary>A file to download: its name, what it is and its bytes.</summary>
public sealed record ExportedRecipeFile(string FileName, string ContentType, byte[] Content);
