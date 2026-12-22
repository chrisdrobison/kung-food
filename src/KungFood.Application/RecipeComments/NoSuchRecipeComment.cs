using FluentResults;

namespace KungFood.Application.RecipeComments;

public sealed class NoSuchRecipeComment()
    : Error("the recipe has no comment with that id in the cookbook");
