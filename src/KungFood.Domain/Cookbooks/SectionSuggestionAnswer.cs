namespace KungFood.Domain.Cookbooks;

/// <summary>What a model made of the recipes in no section: sections, each with recipe numbers, in the shape it is asked for.</summary>
public sealed record SectionSuggestionAnswer(IReadOnlyList<SuggestedSectionAnswer> Sections);
