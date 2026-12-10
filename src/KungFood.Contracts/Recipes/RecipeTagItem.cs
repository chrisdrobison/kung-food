namespace KungFood.Contracts;

/// <summary>A tag in use in a household.</summary>
/// <param name="Label">The tag as typed on the most recently created recipe that has it.</param>
/// <param name="Count">How many of the household's recipes have it.</param>
public sealed record RecipeTagItem(string Label, int Count);
