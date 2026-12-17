namespace KungFood.Domain.Cookbooks;

/// <summary>One section as a model named it: a name and the numbers of the listed recipes it holds.</summary>
public sealed record SuggestedSectionAnswer(string Name, IReadOnlyList<int> Recipes);
