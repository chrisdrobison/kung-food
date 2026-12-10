using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class RemovingARecipesShareOfTheShoppingList
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task Removing_a_recipe_takes_only_its_share_and_an_item_left_with_nothing_goes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await MakeRecipe(
            system,
            sam,
            "Bread",
            Line("200 g flour", 200, "g", "flour"),
            Line("1 tbsp honey", 1, "tbsp", "honey")
        );
        var cake = await MakeRecipe(
            system,
            sam,
            "Cake",
            Line("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );
        await AddRecipe(system, sam, bread);
        await AddRecipe(system, sam, cake);

        var removed = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, bread.Id)
        );

        var items = Items(removed.Value);
        await Assert.That(FoodIds(removed.Value)).IsEquivalentTo(["flour"]);
        var flour = items.Single();
        await Assert.That(flour.Amount.Estimate).IsFalse();
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1), Unit.Cup));
        await Assert.That(RecipeTitles(flour)).IsEquivalentTo(["Cake"]);
    }

    [Test]
    public async Task Removing_a_recipe_leaves_hand_added_items_and_other_recipes_alone()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));
        await AddRecipe(system, sam, cake);
        await AddByHand(system, sam, "1 cup flour");

        var removed = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, cake.Id)
        );

        var flour = ItemFor(removed.Value, "flour");
        await Assert.That(flour.Item.Contributions.Single().RecipeId).IsNull();
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1), Unit.Cup));
    }

    [Test]
    public async Task A_recipe_that_is_not_on_the_list_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));

        var removed = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, cake.Id)
        );

        await Assert.That(removed.HasError<RecipeNotOnShoppingList>()).IsTrue();
    }

    [Test]
    public async Task A_recipe_deleted_from_the_household_can_still_be_taken_off_the_list()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));
        await AddRecipe(system, sam, cake);
        await system.Send<Result>(
            new KungFood.Application.Recipes.DeleteRecipe(sam.Caller, cake.Id)
        );

        var removed = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, cake.Id)
        );

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(removed.Value.Aisles).IsEmpty();
    }
}
