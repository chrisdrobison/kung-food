using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingEntriesOfLinkedRecipes
{
    private static readonly Recipe Dough = WithYield(
        CreateRecipe(
            "Pizza dough",
            CreateLine("500 g flour", 500, Unit.Gram, "flour"),
            CreateLine("1 tsp salt", 1, Unit.Teaspoon, "salt")
        ),
        4,
        "cups"
    );

    private static Recipe CreatePizzaUsing(IngredientLine link, params IngredientLine[] more) =>
        CreateRecipe("Pizza Margherita", [link, .. more]);

    private static IngredientLine CreateDoughLine(Recipe dough) =>
        LinkLineToRecipe(CreateLine("2 cups pizza dough", 2, Unit.Cup, "pizza dough"), dough);

    [Test]
    public async Task A_linked_line_with_a_factor_puts_its_recipes_lines_on_the_list_instead_of_itself()
    {
        var pizza = CreatePizzaUsing(
            CreateDoughLine(Dough),
            CreateLine("1 ball mozzarella", 1, null, "mozzarella")
        );

        var entries = CreateShoppingEntries(pizza, [Dough]);

        await Assert
            .That(entries.Select(e => e.FoodId!))
            .IsEquivalentTo(["flour", "salt", "mozzarella"]);
        await Assert
            .That(entries[0].Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(250), Unit.Gram));
        await Assert
            .That(entries[1].Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 2), Unit.Teaspoon));
    }

    [Test]
    public async Task The_contribution_belongs_to_the_outer_recipe_and_remembers_the_linked_line_and_the_factor()
    {
        var pizza = CreatePizzaUsing(CreateDoughLine(Dough));

        var flour = CreateShoppingEntries(pizza, [Dough], new Rational(2)).First().Contribution;

        await Assert.That(flour.RecipeId).IsEqualTo(pizza.Id);
        await Assert.That(flour.RecipeTitle).IsEqualTo("Pizza Margherita");
        await Assert.That(flour.LineText).IsEqualTo("500 g flour");
        await Assert.That(flour.Scale).IsEqualTo(Rational.One);
        await Assert.That(flour.Quantity).IsEqualTo(Quantity.Exact(new Rational(500), Unit.Gram));
    }

    [Test]
    public async Task A_batch_of_a_recipe_with_no_yield_multiplies_by_the_count()
    {
        var plain = CreateRecipe("Pizza dough", CreateLine("500 g flour", 500, Unit.Gram, "flour"));
        var pizza = CreatePizzaUsing(
            LinkLineToRecipe(CreateLine("1 batch pizza dough", 1, null, "batch pizza dough"), plain)
        );

        var flour = CreateShoppingEntries(pizza, [plain]).Single().Contribution;

        await Assert.That(flour.Quantity).IsEqualTo(Quantity.Exact(new Rational(500), Unit.Gram));
    }

    [Test]
    public async Task A_linked_line_with_no_factor_goes_on_as_itself()
    {
        var servings = WithYield(Dough, 6, "servings");
        var pizza = CreatePizzaUsing(
            LinkLineToRecipe(
                CreateLine("500 g pizza dough", 500, Unit.Gram, "pizza dough"),
                servings
            )
        );

        var entries = CreateShoppingEntries(pizza, [servings]);

        await Assert
            .That(entries.Select(e => e.Contribution.LineText))
            .IsEquivalentTo(["500 g pizza dough"]);
    }

    [Test]
    public async Task A_linked_line_whose_recipe_is_not_among_the_linked_recipes_goes_on_as_itself()
    {
        var pizza = CreatePizzaUsing(CreateDoughLine(Dough));

        var entries = CreateShoppingEntries(pizza, []);

        await Assert
            .That(entries.Select(e => e.Contribution.LineText))
            .IsEquivalentTo(["2 cups pizza dough"]);
    }

    [Test]
    public async Task Leaving_out_the_linked_line_leaves_out_all_of_its_recipes_lines()
    {
        var link = CreateDoughLine(Dough);
        var pizza = CreatePizzaUsing(link, CreateLine("1 ball mozzarella", 1, null, "mozzarella"));

        var entries = CreateShoppingEntries(pizza, [Dough], Rational.One, link.Id);

        await Assert
            .That(entries.Select(e => e.Contribution.LineText))
            .IsEquivalentTo(["1 ball mozzarella"]);
    }

    [Test]
    public async Task A_linked_recipes_own_linked_lines_go_on_as_themselves_scaled_and_are_not_followed()
    {
        var starter = CreateRecipe("Starter", CreateLine("50 g rye", 50, Unit.Gram, "rye"));
        var dough = WithYield(
            CreateRecipe(
                "Pizza dough",
                CreateLine("500 g flour", 500, Unit.Gram, "flour"),
                LinkLineToRecipe(CreateLine("1 batch starter", 1, null, "batch starter"), starter)
            ),
            4,
            "cups"
        );
        var pizza = CreatePizzaUsing(CreateDoughLine(dough));

        var entries = CreateShoppingEntries(pizza, [dough, starter]);

        await Assert
            .That(entries.Select(e => e.Contribution.LineText))
            .IsEquivalentTo(["500 g flour", "1 batch starter"]);
        await Assert
            .That(entries[1].Contribution.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 2)));
    }

    [Test]
    public async Task Two_lines_linking_to_the_same_recipe_each_add_their_share_and_the_list_merges_them()
    {
        var pizza = CreatePizzaUsing(
            CreateDoughLine(Dough),
            LinkLineToRecipe(CreateLine("1 cups pizza dough", 1, Unit.Cup, "pizza dough"), Dough)
        );

        var list = WithRecipe(ShoppingList.Empty, pizza, [Dough]);

        var flour = list.Items.Single(i => i.FoodId == "flour");
        await Assert.That(flour.Contributions.Count).IsEqualTo(2);
        await Assert
            .That(flour.Contributions.Select(c => c.Quantity!))
            .IsEquivalentTo([
                Quantity.Exact(new Rational(250), Unit.Gram),
                Quantity.Exact(new Rational(125), Unit.Gram),
            ]);
    }

    [Test]
    public async Task A_left_out_line_of_a_linked_recipe_is_not_an_entry()
    {
        var pizza = CreatePizzaUsing(CreateDoughLine(Dough));
        var flour = Dough.IngredientGroups[0].Lines[0];

        var entries = CreateShoppingEntries(pizza, [Dough], Rational.One, flour.Id);

        await Assert
            .That(entries.Select(e => e.Contribution.LineText))
            .IsEquivalentTo(["1 tsp salt"]);
    }
}
