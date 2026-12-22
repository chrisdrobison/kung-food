namespace KungFood.Contracts;

/// <summary>A section to make in a cookbook, or the new name of one.</summary>
/// <param name="Name">Its name, 1 to 80 characters once trimmed, and not the name of another section of the cookbook, ignoring case and accents.</param>
public sealed record CookbookSectionName(string? Name);
