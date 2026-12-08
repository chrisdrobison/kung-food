using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class NoSuchRecipe() : Error("no recipe with that id is in the household");
