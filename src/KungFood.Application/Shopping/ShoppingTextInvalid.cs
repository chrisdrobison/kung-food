using FluentResults;
using KungFood.Domain.Shopping;

namespace KungFood.Application.Shopping;

/// <summary>The text of an item to add is blank or longer than <see cref="ShoppingListRules.TextMaxLength"/>.</summary>
public sealed class ShoppingTextInvalid(ShoppingTextProblem problem, int limit)
    : Error("the text of the item is not valid")
{
    public ShoppingTextProblem Problem { get; } = problem;

    public int Limit { get; } = limit;
}
