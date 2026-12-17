using FluentResults;

namespace KungFood.Application.RecipeComments;

public sealed class CommentNotYours() : Error("only the writer may delete the comment");
