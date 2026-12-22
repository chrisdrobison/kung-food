using KungFood.Kitchen;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingEntriesOfRecipes
{
    private static readonly Rational Third = new(1, 3);

    [Test]
    public async Task Each_line_is_an_entry_of_its_catalogue_food_that_remembers_the_recipe_and_its_line()
    {
        var pancakes = CreateRecipe(
            "Pancakes",
            CreateLine("1/3 cup milk", 1, Unit.Cup, "milk", denominator: 3),
            CreateLine("3 eggs", 3, null, "egg")
        );

        var entries = CreateShoppingEntries(pancakes);

        await Assert.That(entries.Select(e => e.FoodId!)).IsEquivalentTo(["milk", "egg"]);
        await Assert.That(entries[0].Text).IsEqualTo("Milk");
        var milk = entries[0].Contribution;
        await Assert.That(milk.RecipeId).IsEqualTo(pancakes.Id);
        await Assert.That(milk.RecipeTitle).IsEqualTo("Pancakes");
        await Assert.That(milk.LineText).IsEqualTo("1/3 cup milk");
        await Assert.That(milk.Quantity).IsEqualTo(Quantity.Exact(Third, Unit.Cup));
        await Assert.That(milk.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_recipe_at_twice_the_scale_doubles_every_amount_exactly()
    {
        var pancakes = CreateRecipe(
            "Pancakes",
            CreateLine("1/3 cup milk", 1, Unit.Cup, "milk", denominator: 3),
            CreateLine("3 eggs", 3, null, "egg")
        );

        var entries = CreateShoppingEntries(pancakes, new Rational(2));

        await Assert
            .That(entries[0].Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(2, 3), Unit.Cup));
        await Assert
            .That(entries[1].Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(6)));
        await Assert.That(entries[0].Contribution.Scale).IsEqualTo(new Rational(2));
    }

    [Test]
    public async Task A_fractional_scale_is_applied_exactly()
    {
        var pancakes = CreateRecipe("Pancakes", CreateLine("1/3 cup milk", 1, Unit.Cup, "milk", 3));

        var entries = CreateShoppingEntries(pancakes, new Rational(3, 2));

        await Assert
            .That(entries.Single().Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 2), Unit.Cup));
        await Assert.That(entries.Single().Contribution.Scale).IsEqualTo(new Rational(3, 2));
    }

    [Test]
    public async Task Lines_left_out_are_not_entries()
    {
        var pancakes = CreateRecipe(
            "Pancakes",
            CreateLine("2 cups flour", 2, Unit.Cup, "flour"),
            CreateLine("1 lemon", 1, null, "lemon"),
            CreateLine("1 tsp salt", 1, Unit.Teaspoon, "salt")
        );
        var lemon = pancakes.IngredientGroups[0].Lines[1].Id;

        var entries = CreateShoppingEntries(pancakes, null, lemon);

        await Assert.That(entries.Select(e => e.FoodId!)).IsEquivalentTo(["flour", "salt"]);
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_know_is_an_entry_of_no_food_named_by_its_food_text()
    {
        var first = CreateRecipe(
            "First",
            CreateLine("2 tbsp unicorn glitter", 2, Unit.Tablespoon, "unicorn glitter")
        );

        var entry = CreateShoppingEntries(first).Single();

        await Assert.That(entry.FoodId).IsNull();
        await Assert.That(entry.Text).IsEqualTo("unicorn glitter");
        await Assert
            .That(entry.Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(2), Unit.Tablespoon));
    }

    [Test]
    public async Task A_line_with_no_amount_is_an_entry_that_adds_none()
    {
        var soup = CreateRecipe("Soup", CreateLine("salt", null, null, "salt"));

        var entry = CreateShoppingEntries(soup).Single();

        await Assert.That(entry.FoodId).IsEqualTo("salt");
        await Assert.That(entry.Contribution.Quantity).IsNull();
    }
}
