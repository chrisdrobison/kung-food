using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class RemovingARecipesShareOfTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Removing_a_recipe_takes_only_its_share_and_an_item_left_with_nothing_goes()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await App.MakeRecipe(
            sam,
            "Bread",
            CreateLine("200 g flour", 200, "g", "flour"),
            CreateLine("1 tbsp honey", 1, "tbsp", "honey")
        );
        var cake = await App.MakeRecipe(
            sam,
            "Cake",
            CreateLine("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );
        await App.AddRecipe(sam, bread);
        await App.AddRecipe(sam, cake);

        var removed = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam, bread.Id)
        );

        var flour = removed.Value.GetItems().Single();
        await Assert.That(removed.Value.GetFoodIds()).IsEquivalentTo(["flour"]);
        await Assert.That(flour.Amount.Estimate).IsFalse();
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1), Unit.Cup));
        await Assert.That(flour.GetRecipeTitles()).IsEquivalentTo(["Cake"]);
        await Assert
            .That((await App.GetShoppingListAsync(sam)).GetFoodIds())
            .IsEquivalentTo(["flour"]);
    }

    [Test]
    public async Task A_recipe_that_is_not_on_the_list_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var cake = await App.MakeRecipe(sam, "Cake", CreateLine("2 cups flour", 2, "cup", "flour"));

        var removed = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam, cake.Id)
        );

        await Assert.That(removed.HasError<RecipeNotOnShoppingList>()).IsTrue();
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_deleted_from_the_household_can_still_be_taken_off_the_list()
    {
        var sam = await App.CreateHouseholdAsync();
        var cake = await App.MakeRecipe(sam, "Cake", CreateLine("2 cups flour", 2, "cup", "flour"));
        await App.AddRecipe(sam, cake);
        await App.Send<Result>(new DeleteRecipe(sam, cake.Id));

        var removed = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam, cake.Id)
        );

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(removed.Value.Aisles).IsEmpty();
        await Assert.That((await App.GetShoppingListAsync(sam)).Aisles).IsEmpty();
    }
}
