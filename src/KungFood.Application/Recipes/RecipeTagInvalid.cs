using FluentResults;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>A tag is too long, has a comma or a control character, repeats another by key, or the recipe has too many. <see cref="Field"/> names it, such as <c>tags[2]</c>.</summary>
public sealed class RecipeTagInvalid(string field, TagProblem problem)
    : Error($"{field} is not a valid tag ({problem})")
{
    public string Field { get; } = field;

    public TagProblem Problem { get; } = problem;
}
