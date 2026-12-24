namespace KungFood.Interactors.Archives;

/// <summary>A recipe of a cookbook in the archive, found in the household, the name of the section the archive puts it in, and whether it was chosen for the cover.</summary>
internal sealed record ArchivedCookbookRecipe(Guid Id, string? Section, bool IsCover);
