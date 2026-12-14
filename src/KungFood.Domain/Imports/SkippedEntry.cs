namespace KungFood.Domain.Imports;

/// <summary>An entry of a Paprika file that is not a recipe that can be read: its name in the file and a plain reason.</summary>
public sealed record SkippedEntry(string Name, string Reason);
