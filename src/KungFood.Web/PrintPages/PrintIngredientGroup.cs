namespace KungFood.Web.PrintPages;

/// <summary>A group of ingredient lines on a print page.</summary>
public sealed record PrintIngredientGroup(string? Name, IReadOnlyList<PrintIngredientLine> Lines);
