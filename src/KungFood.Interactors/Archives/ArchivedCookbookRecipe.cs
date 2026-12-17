namespace KungFood.Interactors.Archives;

/// <summary>A recipe of a cookbook in the archive, found in the household, and the name of the section the archive puts it in.</summary>
internal sealed record ArchivedCookbookRecipe(Guid Id, string? Section);
