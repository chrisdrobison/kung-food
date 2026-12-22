using FluentResults;
using KungFood.Application.Foods;
using KungFood.Domain.Foods;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Foods;

[WolverineHandler]
public static class FoodsHandlers
{
    public static async Task<Result<IReadOnlyList<FoodMatch>>> Handle(
        SearchFoods query,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) => Result.Ok((await foods.GetAsync(cancellationToken)).Search(query.Text));

    public static async Task<Result<HouseholdFoodWeight>> Handle(
        SetHouseholdFoodWeight command,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        if ((await foods.GetAsync(cancellationToken)).Find(command.FoodId) is null)
            return Result.Fail<HouseholdFoodWeight>(new NoSuchFood());
        if (
            HouseholdFoodWeights.CheckNames(command.Measure, command.Preparation) is not null
            || HouseholdFoodWeights.ParseGrams(command.Grams) is not { } grams
        )
            return Result.Fail<HouseholdFoodWeight>(new HouseholdFoodWeightInvalid());
        if (HouseholdFoodWeights.Check(command.Measure, command.Preparation, grams) is not null)
            return Result.Fail<HouseholdFoodWeight>(new HouseholdFoodWeightOutOfRange());

        var weight = new HouseholdFoodWeight(
            command.FoodId,
            command.Measure,
            command.Preparation,
            grams
        );
        await weights.SaveAsync(command.Caller.HouseholdId, weight, cancellationToken);
        return Result.Ok(weight);
    }

    public static async Task<Result> Handle(
        RemoveHouseholdFoodWeight command,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        if (HouseholdFoodWeights.CheckNames(command.Measure, command.Preparation) is not null)
            return Result.Fail(new HouseholdFoodWeightInvalid());

        await weights.RemoveAsync(
            command.Caller.HouseholdId,
            command.FoodId,
            command.Measure,
            command.Preparation,
            cancellationToken
        );
        return Result.Ok();
    }
}
