using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class KeepingRecipesApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_recipe_that_does_not_exist_is_refused_the_same_way_as_another_household_s()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var created = await App.Send<Result<Recipe>>(new CreateRecipe(sam, "Chili", [], []));

        var someoneElses = await App.Send<Result<Recipe>>(new GetRecipe(alex, created.Value.Id));
        var missing = await App.Send<Result<Recipe>>(new GetRecipe(alex, Guid.NewGuid()));

        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(someoneElses.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That(missing.Errors.Single().GetType())
            .IsEqualTo(someoneElses.Errors.Single().GetType());
        await Assert
            .That(missing.Errors.Single().Message)
            .IsEqualTo(someoneElses.Errors.Single().Message);
    }
}
