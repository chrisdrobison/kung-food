using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>The refusals of saving a recipe, said once for the household's own recipes and for a shared cookbook's.</summary>
internal static class RecipeRefusals
{
    public static ProblemDetails? ToProblem(IError error)
    {
        switch (error)
        {
            case RecipeInvalid invalid:
                var problem = Problems.RecipeInvalid.Refusing(
                    SubRecipeSentence(invalid) ?? $"The recipe's {invalid.Field} {invalid.Reason}."
                );
                problem.Extensions["field"] = invalid.Field;
                return problem;
            case RecipeTagInvalid tag:
                var tagProblem = Problems.RecipeTagInvalid.Refusing(
                    $"The recipe's {tag.Field} is not a valid tag: {TagWords(tag.Problem)}."
                );
                tagProblem.Extensions["field"] = tag.Field;
                tagProblem.Extensions["reason"] = TagReason(tag.Problem);
                return tagProblem;
            case RecipeChanged:
                return Problems.RecipeChanged.Refusing(
                    "The recipe was changed after the version this edit started from."
                );
            default:
                return null;
        }
    }

    private static string? SubRecipeSentence(RecipeInvalid invalid) =>
        !invalid.Field.EndsWith(".subRecipeId", StringComparison.Ordinal)
            ? null
            : invalid.Reason switch
            {
                SubRecipes.NotInHousehold => "The linked recipe is not a recipe of this household.",
                SubRecipes.Itself => "A recipe cannot use itself.",
                SubRecipes.Loop => "That recipe already uses this one.",
                _ => null,
            };

    public static string TagReason(TagProblem problem) =>
        problem switch
        {
            TagProblem.TooLong => "too-long",
            TagProblem.TooMany => "too-many",
            TagProblem.HasComma => "has-comma",
            TagProblem.HasControlCharacter => "has-control-character",
            TagProblem.Blank => "blank",
            _ => "duplicate",
        };

    public static string TagWords(TagProblem problem) =>
        problem switch
        {
            TagProblem.TooLong => $"it is over {RecipeTags.LabelMaxLength} characters",
            TagProblem.TooMany => $"a recipe has at most {RecipeTags.Max} tags",
            TagProblem.HasComma => "it has a comma",
            TagProblem.HasControlCharacter => "it has a control character",
            TagProblem.Blank => "it is blank",
            _ => "another tag is the same ignoring case and accents",
        };
}
