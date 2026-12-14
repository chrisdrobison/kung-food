namespace KungFood.Contracts;

/// <summary>An entry of a Paprika file that is not a recipe that can be read.</summary>
/// <param name="Name">The entry's name in the file.</param>
/// <param name="Reason">Why it was left out, in a sentence.</param>
public sealed record SkippedEntryDetail(string Name, string Reason);
