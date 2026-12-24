namespace KungFood.Contracts;

/// <summary>What a cookbook's name, description and colour become. Its recipes are not touched.</summary>
/// <param name="Name">The new name, under the same rules as a new cookbook's.</param>
/// <param name="Description">The new description. Omitted or blank removes it.</param>
/// <param name="Colour">The new colour. Omitted leaves it as it is.</param>
public sealed record CookbookChanges(
    string? Name,
    string? Description,
    CookbookColour? Colour = null
);
