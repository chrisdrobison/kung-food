namespace KungFood.Contracts;

/// <summary>What a cookbook's name and description become. Its recipes are not touched.</summary>
/// <param name="Name">The new name, under the same rules as a new cookbook's.</param>
/// <param name="Description">The new description. Omitted or blank removes it.</param>
public sealed record CookbookChanges(string? Name, string? Description);
