namespace KungFood.Contracts;

/// <summary>What happened in a cookbook.</summary>
/// <param name="Entries">The newest 50 entries, newest first.</param>
public sealed record CookbookActivityItem(IReadOnlyList<CookbookActivityEntryItem> Entries);
