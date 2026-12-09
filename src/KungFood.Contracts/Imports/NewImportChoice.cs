namespace KungFood.Contracts;

/// <summary>The recipes to import from a document that holds several.</summary>
/// <param name="Indexes">The places (from 0) of the recipes to import, as the import's found recipes number them: at least one, each one of them, none twice, unless <paramref name="Whole"/> is set.</param>
/// <param name="Whole">Import the whole text as one recipe, as it was read before it was split. Then no indexes are given. Asking again answers the same import.</param>
public sealed record NewImportChoice(IReadOnlyList<int>? Indexes = null, bool Whole = false);
