using FluentResults;

namespace KungFood.Application.Recipes;

/// <summary>A recipe part is missing, too long or not understood. <see cref="Field"/> names it, such as <c>title</c>.</summary>
public sealed class RecipeInvalid(string field, string reason) : Error($"{field} {reason}")
{
    public string Field { get; } = field;

    public string Reason { get; } = reason;
}
