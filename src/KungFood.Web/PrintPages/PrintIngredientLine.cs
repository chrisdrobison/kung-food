namespace KungFood.Web.PrintPages;

/// <summary>An ingredient line on a print page, with what is said after it when it is scaled.</summary>
public sealed record PrintIngredientLine(string Text, string? Remark = null);
