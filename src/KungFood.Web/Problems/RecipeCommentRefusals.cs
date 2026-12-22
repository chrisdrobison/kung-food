using FluentResults;
using KungFood.Application.RecipeComments;
using KungFood.Domain.RecipeComments;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>Maps recipe-comment errors to problem results.</summary>
internal static class RecipeCommentRefusals
{
    public static ObjectResult? ToResult(IError error)
    {
        switch (error)
        {
            case RecipeCommentInvalid invalid:
                var problem = Problems.CommentInvalid.CreateProblemDetails(
                    invalid.Problem == RecipeCommentProblem.Blank
                        ? "Write a comment first."
                        : $"A comment can be up to {RecipeCommentRules.TextMaxLength} characters."
                );
                problem.Extensions["reason"] =
                    invalid.Problem == RecipeCommentProblem.Blank ? "blank" : "too-long";
                return new ObjectResult(problem) { StatusCode = Problems.CommentInvalid.Status };
            case CommentsNotAllowed:
                return new ObjectResult(
                    Problems.CommentsNotAllowed.CreateProblemDetails(
                        "Your household can read this cookbook, not comment on it."
                    )
                )
                {
                    StatusCode = Problems.CommentsNotAllowed.Status,
                };
            case CommentNotYours:
                return new ObjectResult(
                    Problems.CommentNotYours.CreateProblemDetails(
                        "Only the person who wrote a comment, or the household that has the cookbook, can delete it."
                    )
                )
                {
                    StatusCode = Problems.CommentNotYours.Status,
                };
            case NoSuchRecipeComment:
                return new ObjectResult(
                    Problems.NoSuchComment.CreateProblemDetails("There is no such comment.")
                )
                {
                    StatusCode = Problems.NoSuchComment.Status,
                };
            default:
                return null;
        }
    }
}
