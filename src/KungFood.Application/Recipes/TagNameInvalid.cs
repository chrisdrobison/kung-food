using FluentResults;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>The new name of a tag is blank, too long, or has a comma or a control character.</summary>
public sealed class TagNameInvalid(TagProblem problem)
    : Error($"the new tag name is not valid ({problem})")
{
    public TagProblem Problem { get; } = problem;
}
