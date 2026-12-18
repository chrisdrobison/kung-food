using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class MergingRecipesOnTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_weight_and_a_volume_of_the_same_food_become_one_item_with_an_estimated_total_in_grams()
    {
        var sam = await App.NewHouseholdAsync();
        var bread = await App.MakeRecipe(sam, "Bread", Line("200 g flour", 200, "g", "flour"));
        var cake = await App.MakeRecipe(
            sam,
            "Cake",
            Line("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );

        await App.AddRecipe(sam, bread);
        var added = await App.AddRecipe(sam, cake);

        var flour = added.Value.ItemFor("flour");
        await Assert.That(added.Value.Items().Count).IsEqualTo(1);
        await Assert.That(flour.Item.Text).IsEqualTo("Flour");
        await Assert.That(flour.Amount.Estimate).IsTrue();
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(325), Unit.Gram));
        await Assert.That(flour.RecipeTitles()).IsEquivalentTo(["Bread", "Cake"]);
        await Assert.That((await App.Listed(sam)).ItemFor("flour").Amount.Estimate).IsTrue();
    }

    [Test]
    public async Task A_fractional_scale_is_kept_exactly_and_applied_to_every_amount()
    {
        var sam = await App.NewHouseholdAsync();
        var pancakes = await App.MakeRecipe(
            sam,
            "Pancakes",
            Line("1/3 cup milk", 1, "cup", "milk", denominator: 3),
            Line("3 eggs", 3, null, "egg")
        );

        await App.AddRecipe(sam, pancakes, 3, 2);

        var milk = (await App.Listed(sam)).ItemFor("milk");
        await Assert
            .That(milk.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1, 2), Unit.Cup));
        await Assert.That(milk.Item.Contributions.Single().Scale).IsEqualTo(new Rational(3, 2));
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(2L, null)]
    public async Task A_scale_that_is_not_above_zero_or_is_half_given_is_refused_and_adds_nothing(
        long? numerator,
        long? denominator
    )
    {
        var sam = await App.NewHouseholdAsync();
        var pancakes = await App.MakeRecipe(sam, "Pancakes", Line("2 eggs", 2, null, "egg"));

        var added = await App.AddRecipe(sam, pancakes, numerator, denominator);

        await Assert.That(added.HasError<ShoppingScaleInvalid>()).IsTrue();
        await Assert.That((await App.Listed(sam)).Aisles).IsEmpty();
    }

    [Test]
    public async Task Adding_the_same_recipe_again_replaces_its_share_and_never_counts_it_twice()
    {
        var sam = await App.NewHouseholdAsync();
        var pancakes = await App.MakeRecipe(
            sam,
            "Pancakes",
            Line("2 cups flour", 2, "cup", "flour"),
            Line("1 lemon", 1, null, "lemon")
        );

        await App.AddRecipe(sam, pancakes);
        var again = await App.AddRecipe(sam, pancakes, 3, 1);

        await Assert.That(again.Value.Items().Count).IsEqualTo(2);
        await Assert
            .That(again.Value.ItemFor("flour").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(6), Unit.Cup));
        await Assert.That(again.Value.ItemFor("flour").Item.Contributions.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_line_left_out_the_second_time_goes_from_the_list()
    {
        var sam = await App.NewHouseholdAsync();
        var pancakes = await App.MakeRecipe(
            sam,
            "Pancakes",
            Line("2 cups flour", 2, "cup", "flour"),
            Line("1 lemon", 1, null, "lemon"),
            Line("1 tsp salt", 1, "tsp", "salt")
        );
        var (flour, lemon) = (
            pancakes.IngredientGroups[0].Lines[0].Id,
            pancakes.IngredientGroups[0].Lines[1].Id
        );

        var first = await App.AddRecipe(sam, pancakes, null, null, lemon);
        var second = await App.AddRecipe(sam, pancakes, null, null, flour, lemon);

        await Assert.That(first.Value.FoodIds()).IsEquivalentTo(["flour", "salt"]);
        await Assert.That(second.Value.FoodIds()).IsEquivalentTo(["salt"]);
        await Assert.That((await App.Listed(sam)).FoodIds()).IsEquivalentTo(["salt"]);
    }

    [Test]
    public async Task A_recipe_that_is_not_in_the_household_cannot_be_added()
    {
        var sam = await App.NewHouseholdAsync();

        var added = await App.Send<FluentResults.Result<KungFood.Domain.Shopping.ShoppingListView>>(
            new AddRecipeToShoppingList(sam, Guid.NewGuid(), null, null, [])
        );

        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(App.Notices.SentTo(sam.HouseholdId)).IsEmpty();
    }

    [Test]
    public async Task A_linked_recipes_ingredients_go_on_the_list_as_the_outer_recipes_share_and_the_link_itself_does_not()
    {
        var sam = await App.NewHouseholdAsync();
        var dough = await App.MakeDough(sam);
        var pizza = await App.MakePizzaOn(sam, dough);

        var added = await App.AddRecipe(sam, pizza);

        var flour = added.Value.ItemFor("flour");
        await Assert.That(added.Value.FoodIds()).IsEquivalentTo(["flour"]);
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(250), Unit.Gram));
        await Assert.That(flour.RecipeTitles()).IsEquivalentTo(["Pizza Margherita"]);
    }
}
