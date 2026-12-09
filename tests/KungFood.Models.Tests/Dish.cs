namespace KungFood.Models.Tests;

public sealed record Dish(
    string Title,
    IReadOnlyList<string> Ingredients,
    int? Servings,
    Course Course
);
