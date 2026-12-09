namespace KungFood.Domain.Recipes;

public sealed record NoteRemoved(string Text) : RecipeChange;
