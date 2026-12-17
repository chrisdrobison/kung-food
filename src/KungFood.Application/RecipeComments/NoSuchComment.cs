using FluentResults;

namespace KungFood.Application.RecipeComments;

public sealed class NoSuchComment()
    : Error("the recipe has no comment with that id in the cookbook");
