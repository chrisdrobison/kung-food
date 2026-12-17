using FluentResults;
using KungFood.Application.RecipeComments;
using KungFood.Domain.RecipeComments;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>The refusals of commenting on a recipe, said once for the household that has the cookbook and the one that reads it.</summary>
internal static class RecipeCommentRefusals
{
    public static ObjectResult? ToResult(IError error)
    {
        switch (error)
        {
            case CommentInvalid invalid:
                var problem = Problems.CommentInvalid.Refusing(
                    invalid.Problem == RecipeCommentProblem.Blank
                        ? "Write a comment first."
                        : $"A comment can be up to {RecipeCommentRules.TextMaxLength} characters."
                );
                problem.Extensions["reason"] =
                    invalid.Problem == RecipeCommentProblem.Blank ? "blank" : "too-long";
                return new ObjectResult(problem) { StatusCode = Problems.CommentInvalid.Status };
            case CommentsNotAllowed:
                return new ObjectResult(
                    Problems.CommentsNotAllowed.Refusing(
                        "Your household can read this cookbook, not comment on it."
                    )
                )
                {
                    StatusCode = Problems.CommentsNotAllowed.Status,
                };
            case CommentNotYours:
                return new ObjectResult(
                    Problems.CommentNotYours.Refusing(
                        "Only the person who wrote a comment, or the household that has the cookbook, can delete it."
                    )
                )
                {
                    StatusCode = Problems.CommentNotYours.Status,
                };
            case NoSuchComment:
                return new ObjectResult(
                    Problems.NoSuchComment.Refusing("There is no such comment.")
                )
                {
                    StatusCode = Problems.NoSuchComment.Status,
                };
            default:
                return null;
        }
    }
}
