using FluentResults;
using KungFood.Application.Foods;
using KungFood.Domain.Foods;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Foods;

[WolverineHandler]
public static class FoodsHandlers
{
    public static async Task<Result<IReadOnlyList<Food>>> Handle(
        SearchFoods query,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) => Result.Ok((await foods.GetAsync(cancellationToken)).Search(query.Text));
}
