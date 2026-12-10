using KungFood.Domain.Foods;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class MergingRecipesOnTheShoppingList
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task A_new_household_has_an_empty_list()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        await Assert.That((await Listed(system, sam)).Aisles).IsEmpty();
    }

    [Test]
    public async Task A_weight_and_a_volume_of_the_same_food_become_one_item_with_an_estimated_total_in_grams()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await MakeRecipe(system, sam, "Bread", Line("200 g flour", 200, "g", "flour"));
        var cake = await MakeRecipe(
            system,
            sam,
            "Cake",
            Line("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );

        await AddRecipe(system, sam, bread);
        var added = await AddRecipe(system, sam, cake);

        var flour = ItemFor(added.Value, "flour");
        await Assert.That(Items(added.Value).Count).IsEqualTo(1);
        await Assert.That(flour.Item.Text).IsEqualTo("Flour");
        await Assert.That(flour.Amount.Estimate).IsTrue();
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(325), Unit.Gram));
        await Assert.That(RecipeTitles(flour)).IsEquivalentTo(["Bread", "Cake"]);
    }

    [Test]
    public async Task Two_volumes_of_the_same_food_add_exactly_and_are_not_an_estimate()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var latte = await MakeRecipe(system, sam, "Latte", Line("1 cup milk", 1, "cup", "milk"));
        var sauce = await MakeRecipe(system, sam, "Sauce", Line("2 tbsp milk", 2, "tbsp", "milk"));

        await AddRecipe(system, sam, latte);
        var added = await AddRecipe(system, sam, sauce);

        var milk = ItemFor(added.Value, "milk");
        await Assert.That(milk.Amount.Estimate).IsFalse();
        await Assert
            .That(milk.Amount.Parts.Single())
            .IsEqualTo(
                Quantity.Exact(Unit.Cup.ToBase + 2 * Unit.Tablespoon.ToBase, Unit.Milliliter)
            );
    }

    [Test]
    public async Task Amounts_that_cannot_be_weighed_stay_apart_as_parts()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await MakeRecipe(
            system,
            sam,
            "Soup",
            Line("2 cups fish sauce", 2, "cup", "fish sauce")
        );
        var noodles = await MakeRecipe(
            system,
            sam,
            "Noodles",
            Line("3 bottles fish sauce", 3, null, "fish sauce")
        );

        await AddRecipe(system, sam, soup);
        var added = await AddRecipe(system, sam, noodles);

        var sauce = ItemFor(added.Value, "fish-sauce");
        await Assert.That(sauce.Amount.Estimate).IsFalse();
        await Assert
            .That(sauce.Amount.Parts)
            .IsEquivalentTo([
                Quantity.Exact(new Rational(2), Unit.Cup),
                Quantity.Exact(new Rational(3)),
            ]);
    }

    [Test]
    public async Task A_recipe_added_at_twice_the_scale_doubles_every_amount_exactly()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pancakes = await MakeRecipe(
            system,
            sam,
            "Pancakes",
            Line("1/3 cup milk", 1, "cup", "milk", denominator: 3),
            Line("3 eggs", 3, null, "egg")
        );

        var added = await AddRecipe(system, sam, pancakes, 2, 1);

        await Assert
            .That(ItemFor(added.Value, "milk").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(2, 3), Unit.Cup));
        await Assert
            .That(ItemFor(added.Value, "egg").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(6)));
        await Assert
            .That(ItemFor(added.Value, "milk").Item.Contributions.Single().Scale)
            .IsEqualTo(new Rational(2));
    }

    [Test]
    public async Task A_fractional_scale_is_kept_exactly()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pancakes = await MakeRecipe(
            system,
            sam,
            "Pancakes",
            Line("1/3 cup milk", 1, "cup", "milk", denominator: 3)
        );

        var added = await AddRecipe(system, sam, pancakes, 3, 2);

        await Assert
            .That(ItemFor(added.Value, "milk").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1, 2), Unit.Cup));
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(-1L, 1L)]
    [Arguments(1L, 0L)]
    [Arguments(2L, null)]
    [Arguments(1_000_001L, 1L)]
    public async Task A_scale_that_is_not_above_zero_or_is_half_given_is_refused_and_adds_nothing(
        long? numerator,
        long? denominator
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pancakes = await MakeRecipe(system, sam, "Pancakes", Line("2 eggs", 2, null, "egg"));

        var added = await AddRecipe(system, sam, pancakes, numerator, denominator);

        await Assert
            .That(added.HasError<KungFood.Application.Shopping.ShoppingScaleInvalid>())
            .IsTrue();
        await Assert.That((await Listed(system, sam)).Aisles).IsEmpty();
    }

    [Test]
    public async Task Adding_the_same_recipe_again_replaces_its_share_and_never_counts_it_twice()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pancakes = await MakeRecipe(
            system,
            sam,
            "Pancakes",
            Line("2 cups flour", 2, "cup", "flour"),
            Line("1 lemon", 1, null, "lemon")
        );

        await AddRecipe(system, sam, pancakes);
        var again = await AddRecipe(system, sam, pancakes, 3, 1);

        await Assert.That(Items(again.Value).Count).IsEqualTo(2);
        await Assert
            .That(ItemFor(again.Value, "flour").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(6), Unit.Cup));
        await Assert.That(ItemFor(again.Value, "flour").Item.Contributions.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Lines_left_out_are_not_added_and_a_line_left_out_the_second_time_goes_from_the_list()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pancakes = await MakeRecipe(
            system,
            sam,
            "Pancakes",
            Line("2 cups flour", 2, "cup", "flour"),
            Line("1 lemon", 1, null, "lemon"),
            Line("1 tsp salt", 1, "tsp", "salt")
        );
        var lemon = pancakes.IngredientGroups[0].Lines[1].Id;

        var first = await AddRecipe(system, sam, pancakes, null, null, lemon);
        var foods = FoodIds(first.Value);
        var second = await AddRecipe(
            system,
            sam,
            pancakes,
            null,
            null,
            pancakes.IngredientGroups[0].Lines[0].Id,
            lemon
        );

        await Assert.That(foods).IsEquivalentTo(["flour", "salt"]);
        await Assert.That(FoodIds(second.Value)).IsEquivalentTo(["salt"]);
    }

    [Test]
    public async Task Two_lines_of_one_food_in_one_recipe_make_one_item_with_two_contributions()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(
            system,
            sam,
            "Cake",
            Line("2 eggs", 2, null, "egg"),
            Line("1 egg, beaten, for the glaze", 1, null, "egg")
        );

        var added = await AddRecipe(system, sam, cake);

        var egg = ItemFor(added.Value, "egg");
        await Assert.That(egg.Item.Contributions.Count).IsEqualTo(2);
        await Assert.That(egg.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(3)));
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_know_is_its_own_item_and_never_merges_across_recipes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var first = await MakeRecipe(
            system,
            sam,
            "First",
            Line("2 tbsp unicorn glitter", 2, "tbsp", "unicorn glitter")
        );
        var second = await MakeRecipe(
            system,
            sam,
            "Second",
            Line("1 tbsp unicorn glitter", 1, "tbsp", "unicorn glitter")
        );

        await AddRecipe(system, sam, first);
        var added = await AddRecipe(system, sam, second);

        var items = Items(added.Value);
        await Assert.That(items.Count).IsEqualTo(2);
        await Assert.That(items.All(i => i.Item.FoodId is null)).IsTrue();
        await Assert.That(items.All(i => i.Item.Text == "unicorn glitter")).IsTrue();
        await Assert
            .That(items.Select(i => i.Amount.Parts.Single()))
            .IsEquivalentTo([
                Quantity.Exact(new Rational(2), Unit.Tablespoon),
                Quantity.Exact(new Rational(1), Unit.Tablespoon),
            ]);
    }

    [Test]
    public async Task A_line_with_no_amount_is_listed_and_adds_no_amount()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await MakeRecipe(
            system,
            sam,
            "Soup",
            Line("salt", null, null, "salt"),
            Line("1 tsp salt", 1, "tsp", "salt")
        );
        var stew = await MakeRecipe(system, sam, "Stew", Line("salt", null, null, "salt"));

        await AddRecipe(system, sam, soup);
        var added = await AddRecipe(system, sam, stew);

        var salt = ItemFor(added.Value, "salt");
        await Assert.That(salt.Item.Contributions.Count).IsEqualTo(3);
        await Assert
            .That(salt.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(1), Unit.Teaspoon));
    }

    [Test]
    public async Task A_recipe_that_is_not_in_the_household_cannot_be_added()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var added = await system.Send<FluentResults.Result<ShoppingListView>>(
            new KungFood.Application.Shopping.AddRecipeToShoppingList(
                sam.Caller,
                Guid.NewGuid(),
                null,
                null,
                []
            )
        );

        await Assert.That(added.HasError<KungFood.Application.Recipes.NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task An_item_is_added_to_the_first_unchecked_item_of_its_food_only()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));
        var bread = await MakeRecipe(system, sam, "Bread", Line("3 cups flour", 3, "cup", "flour"));
        var first = await AddRecipe(system, sam, cake);
        var flour = ItemFor(first.Value, "flour");
        await system.Send<FluentResults.Result<ShoppingListView>>(
            new KungFood.Application.Shopping.SetShoppingItemChecked(
                sam.Caller,
                flour.Item.Id,
                true
            )
        );

        var added = await AddRecipe(system, sam, bread);

        var items = Items(added.Value).Where(i => i.Item.FoodId == "flour").ToList();
        await Assert.That(items.Count).IsEqualTo(2);
        await Assert.That(items.Select(i => i.Item.Checked)).IsEquivalentTo([true, false]);
        await Assert.That(items.Single(i => !i.Item.Checked).Item.Id).IsNotEqualTo(flour.Item.Id);
    }

    [Test]
    public async Task The_aisle_of_an_item_is_the_catalogues()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));

        var added = await AddRecipe(system, sam, cake);

        await Assert
            .That(added.Value.Aisles.Single().Aisle)
            .IsEqualTo(FoodAisle.BakingAndSweeteners);
    }
}
