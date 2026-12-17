using FluentResults;

namespace KungFood.Application.RecipeComments;

public sealed class CommentsNotAllowed()
    : Error("the household may read the cookbook but not comment on it");
