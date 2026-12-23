namespace KungFood.SampleData.Model;

public sealed record CookbookData(
    string Name,
    string? Description,
    IReadOnlyList<CookbookSectionData>? Sections,
    IReadOnlyList<string>? Recipes
);
