namespace KungFood.Contracts;

/// <summary>Which tag to rename and what it becomes.</summary>
/// <param name="From">The tag to rename, found ignoring case and accents.</param>
/// <param name="To">The new name, under the rules for a tag. When another tag already has it, ignoring case and accents, the two become one and that tag's spelling stays.</param>
public sealed record TagRename(string? From, string? To);
