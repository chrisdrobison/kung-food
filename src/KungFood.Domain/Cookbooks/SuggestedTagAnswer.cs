namespace KungFood.Domain.Cookbooks;

/// <summary>One tag as a model named it: a label and the numbers of the listed recipes it goes on.</summary>
public sealed record SuggestedTagAnswer(string Label, IReadOnlyList<int> Recipes);
