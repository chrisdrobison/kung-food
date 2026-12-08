namespace KungFood.Domain.Recipes;

public sealed record StepTextChanged(Step Before, Step After) : RecipeChange;
