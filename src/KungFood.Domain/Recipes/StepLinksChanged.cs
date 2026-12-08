namespace KungFood.Domain.Recipes;

public sealed record StepLinksChanged(Step Before, Step After) : RecipeChange;
