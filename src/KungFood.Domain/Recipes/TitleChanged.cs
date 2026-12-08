namespace KungFood.Domain.Recipes;

public sealed record TitleChanged(string From, string To) : RecipeChange;
