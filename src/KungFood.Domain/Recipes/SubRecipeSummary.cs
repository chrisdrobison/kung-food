namespace KungFood.Domain.Recipes;

/// <summary>What a line that uses another recipe of the household needs to know of it: its title and what it makes.</summary>
public sealed record SubRecipeSummary(string Title, RecipeYield? Yield);
