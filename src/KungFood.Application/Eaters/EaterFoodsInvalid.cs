using FluentResults;
using KungFood.Domain.Eaters;

namespace KungFood.Application.Eaters;

public sealed class EaterFoodsInvalid(EaterFoodsFault fault) : Error("the foods are not valid")
{
    public EaterFoodsProblem Problem { get; } = fault.Problem;

    public string? FoodId { get; } = fault.FoodId;
}
