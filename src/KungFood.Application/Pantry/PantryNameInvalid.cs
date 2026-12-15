using FluentResults;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>The name of a location is blank or longer than <see cref="PantryRules.NameMaxLength"/>.</summary>
public sealed class PantryNameInvalid(PantryProblem problem)
    : Error("the name of the location is not valid")
{
    public PantryProblem Problem { get; } = problem;
}
