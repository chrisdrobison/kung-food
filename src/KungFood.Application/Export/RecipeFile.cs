namespace KungFood.Application.Export;

/// <summary>A file to download: its name, what it is and its bytes.</summary>
public sealed record RecipeFile(string FileName, string ContentType, byte[] Content);
