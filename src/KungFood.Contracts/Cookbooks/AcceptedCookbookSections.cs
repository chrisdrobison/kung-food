namespace KungFood.Contracts;

/// <summary>The suggested sections a member accepted, whole or in part.</summary>
/// <param name="Sections">Each section with the recipes to put in it. A new section is made at the end, in this order; a section the cookbook has gets its recipes at its end.</param>
public sealed record AcceptedCookbookSections(IReadOnlyList<SuggestedCookbookSection>? Sections);
