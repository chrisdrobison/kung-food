using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class NoSuchRecipeVersion()
    : Error("the recipe has no saved version with that number");
