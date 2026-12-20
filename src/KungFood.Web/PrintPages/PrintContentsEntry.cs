namespace KungFood.Web.PrintPages;

/// <summary>One line of the contents: a recipe's number in the cookbook and its title.</summary>
public sealed record PrintContentsEntry(int Number, string Title);
