using FluentResults;
using KungFood.Domain.Cookbooks;

namespace KungFood.Application.Cookbooks;

/// <summary>The name is blank once cleaned, or longer than <see cref="CookbookRules.NameMaxLength"/>.</summary>
public sealed class CookbookNameInvalid(CookbookNameProblem problem)
    : Error($"the name is not valid ({problem})")
{
    public CookbookNameProblem Problem { get; } = problem;
}
