namespace KungFood.Domain.Eaters;

/// <summary>What is wrong with a list of foods an eater does not eat. <paramref name="FoodId"/> is the food at fault, when one is.</summary>
public sealed record EaterFoodsFault(EaterFoodsProblem Problem, string? FoodId);
