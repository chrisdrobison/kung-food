using FluentResults;
using KungFood.Domain.RecipeComments;

namespace KungFood.Application.RecipeComments;

/// <summary>The text is blank once cleaned, or longer than <see cref="RecipeCommentRules.TextMaxLength"/>.</summary>
public sealed class RecipeCommentInvalid(RecipeCommentProblem problem)
    : Error($"the comment is not valid ({problem})")
{
    public RecipeCommentProblem Problem { get; } = problem;
}
