namespace KungFood.Domain.Imports;

/// <summary>A recipe the household already has that an import looks like, with the title it had when the import was drafted.</summary>
public sealed record ImportDuplicate(Guid RecipeId, string Title, DuplicateReason Reason);
