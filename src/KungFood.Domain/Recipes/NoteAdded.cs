namespace KungFood.Domain.Recipes;

public sealed record NoteAdded(string Text) : RecipeChange;
