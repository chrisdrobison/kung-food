namespace KungFood.Contracts;

/// <summary>The groups of recipes in a cookbook that look alike. Nothing is saved.</summary>
/// <param name="Groups">In the cookbook's order of each group's first recipe; empty when none look alike.</param>
public sealed record CookbookDuplicates(IReadOnlyList<CookbookDuplicateGroup> Groups);
