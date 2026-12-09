namespace KungFood.Domain.Recipes;

public sealed record NoteChanged(string From, string To) : RecipeChange;
