namespace KungFood.Contracts;

/// <summary>Which parts of a draft a model copied from the page's readable text because the page's recipe data lacked them.</summary>
/// <param name="Title">The title came from the page text by a model.</param>
/// <param name="Ingredients">The ingredient lines, as a whole, came from the page text by a model.</param>
/// <param name="Steps">The steps, as a whole, came from the page text by a model.</param>
public sealed record ImportDraftAiPartsDetail(bool Title, bool Ingredients, bool Steps);
