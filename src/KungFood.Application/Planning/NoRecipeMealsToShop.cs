using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>No meal was named, or none of those named is a recipe whose recipe still exists.</summary>
public sealed class NoRecipeMealsToShop() : Error("no recipe meal to put on the shopping list");
