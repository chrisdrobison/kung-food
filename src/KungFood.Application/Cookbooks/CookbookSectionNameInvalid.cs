using FluentResults;
using KungFood.Domain.Cookbooks;

namespace KungFood.Application.Cookbooks;

/// <summary>The section's name is blank once cleaned, or longer than <see cref="CookbookRules.NameMaxLength"/>.</summary>
public sealed class CookbookSectionNameInvalid(CookbookNameProblem problem)
    : Error($"the section's name is not valid ({problem})")
{
    public CookbookNameProblem Problem { get; } = problem;
}
