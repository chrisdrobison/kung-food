namespace KungFood.Application.PublicCookbooks;

/// <summary>A section of a public cookbook page: its name and which of the page's recipes it holds, in order.</summary>
public sealed record PublicCookbookSection(string Name, IReadOnlyList<Guid> RecipeIds);
