using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using static KungFood.Domain.Shopping.ShoppingListRules;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class MergingShoppingEntries
{
    [Test]
    public async Task A_line_of_a_food_already_on_the_list_joins_that_item_and_keeps_what_each_line_added()
    {
        var pie = CreateRecipe("Pie", CreateLine("2 lemons", 2, null, "lemon"));
        var list = WithRecipe(ShoppingList.Empty, pie);

        var added = Add(list, [CreateTypedEntry("3 lemons")], Noon);

        var lemons = added.Items.Single();
        await Assert
            .That(lemons.Contributions.Select(c => c.LineText))
            .IsEquivalentTo(["2 lemons", "3 lemons"]);
        await Assert
            .That(lemons.Contributions.Select(c => c.RecipeId == pie.Id))
            .IsEquivalentTo([true, false]);
    }

    [Test]
    public async Task A_line_joins_the_first_unchecked_item_of_its_food_only()
    {
        var list = CreateListFromTyped("2 cups flour");
        var ticked = SetChecked(list, list.Items[0].Id, true)!;

        var second = Add(ticked, [CreateTypedEntry("3 cups flour")], Noon);
        var third = Add(second, [CreateTypedEntry("1 cup flour")], Noon);

        await Assert
            .That(third.Items.Select(i => i.Checked))
            .IsEquivalentTo([true, false], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(third.Items[0].Contributions.Count).IsEqualTo(1);
        await Assert.That(third.Items[1].Contributions.Count).IsEqualTo(2);
        await Assert.That(third.Items[1].Id).IsNotEqualTo(third.Items[0].Id);
    }

    [Test]
    public async Task Two_lines_of_one_food_in_one_recipe_make_one_item_with_two_contributions()
    {
        var cake = CreateRecipe(
            "Cake",
            CreateLine("2 eggs", 2, null, "egg"),
            CreateLine("1 egg, beaten, for the glaze", 1, null, "egg")
        );

        var list = WithRecipe(ShoppingList.Empty, cake);

        var egg = list.Items.Single();
        await Assert.That(egg.Contributions.Count).IsEqualTo(2);
        await Assert
            .That(egg.Contributions.Select(c => c.Quantity!))
            .IsEquivalentTo([Quantity.Exact(new Rational(2)), Quantity.Exact(new Rational(1))]);
    }

    [Test]
    public async Task A_line_of_no_known_food_is_an_item_of_its_own_and_never_joins_another()
    {
        var first = CreateRecipe(
            "First",
            CreateLine("2 tbsp unicorn glitter", 2, Unit.Tablespoon, "unicorn glitter")
        );
        var second = CreateRecipe(
            "Second",
            CreateLine("1 tbsp unicorn glitter", 1, Unit.Tablespoon, "unicorn glitter")
        );

        var list = WithRecipe(WithRecipe(ShoppingList.Empty, first), second);
        var twice = Add(
            Add(ShoppingList.Empty, [CreateTypedEntry("unicorn glitter")], Noon),
            [CreateTypedEntry("unicorn glitter")],
            Noon
        );

        await Assert.That(list.Items.Count).IsEqualTo(2);
        await Assert
            .That(list.Items.All(i => i.FoodId is null && i.Contributions.Count == 1))
            .IsTrue();
        await Assert.That(twice.Items.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Putting_a_recipe_on_again_replaces_its_share_and_never_counts_it_twice()
    {
        var pancakes = CreateRecipe(
            "Pancakes",
            CreateLine("2 cups flour", 2, Unit.Cup, "flour"),
            CreateLine("1 lemon", 1, null, "lemon")
        );
        var once = WithRecipe(ShoppingList.Empty, pancakes);

        var again = ReplaceRecipe(
            once,
            pancakes.Id,
            CreateShoppingEntries(pancakes, new Rational(3)),
            Noon
        );

        await Assert.That(again.Items.Count).IsEqualTo(2);
        var flour = again.Items.Single(i => i.FoodId == "flour");
        await Assert
            .That(flour.Contributions.Single().Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(6), Unit.Cup));
    }

    [Test]
    public async Task Replacing_a_recipe_s_share_with_fewer_lines_takes_the_others_off_and_leaves_other_recipes_alone()
    {
        var pancakes = CreateRecipe(
            "Pancakes",
            CreateLine("2 cups flour", 2, Unit.Cup, "flour"),
            CreateLine("1 tsp salt", 1, Unit.Teaspoon, "salt")
        );
        var bread = CreateRecipe("Bread", CreateLine("3 cups flour", 3, Unit.Cup, "flour"));
        var list = WithRecipe(WithRecipe(ShoppingList.Empty, pancakes), bread);
        var flourLine = pancakes.IngredientGroups[0].Lines[0].Id;

        var replaced = ReplaceRecipe(
            list,
            pancakes.Id,
            CreateShoppingEntries(pancakes, null, flourLine),
            Noon
        );

        await Assert.That(GetFoodIds(replaced)).IsEquivalentTo(["flour", "salt"]);
        await Assert
            .That(
                replaced
                    .Items.Single(i => i.FoodId == "flour")
                    .Contributions.Select(c => c.RecipeTitle!)
            )
            .IsEquivalentTo(["Bread"]);
    }

    [Test]
    public async Task Taking_a_recipe_off_removes_only_its_lines_and_an_item_left_with_none_goes()
    {
        var bread = CreateRecipe(
            "Bread",
            CreateLine("200 g flour", 200, Unit.Gram, "flour"),
            CreateLine("1 tbsp honey", 1, Unit.Tablespoon, "honey")
        );
        var cake = CreateRecipe("Cake", CreateLine("1 cup flour", 1, Unit.Cup, "flour"));
        var list = Add(
            WithRecipe(WithRecipe(ShoppingList.Empty, bread), cake),
            [CreateTypedEntry("1 cup flour")],
            Noon
        );

        var without = WithoutRecipe(list, bread.Id);

        var flour = without.Items.Single();
        await Assert.That(flour.FoodId).IsEqualTo("flour");
        await Assert
            .That(flour.Contributions.Select(c => c.RecipeTitle ?? "by hand"))
            .IsEquivalentTo(["Cake", "by hand"]);
        await Assert.That(HasRecipe(without, bread.Id)).IsFalse();
        await Assert.That(HasRecipe(without, cake.Id)).IsTrue();
    }

    [Test]
    public async Task An_item_sent_again_under_the_same_id_changes_nothing()
    {
        var id = Guid.NewGuid();

        var first = AddOnce(ShoppingList.Empty, id, CreateTypedEntry("oat milk"), Noon);
        var again = AddOnce(first!, id, CreateTypedEntry("oat milk"), Noon);

        await Assert.That(first!.Items.Single().Id).IsEqualTo(id);
        await Assert.That(first.Items.Single().Contributions.Single().Id).IsEqualTo(id);
        await Assert.That(again).IsNull();
    }

    [Test]
    public async Task A_line_that_joined_an_item_is_recognised_by_its_id_when_sent_again()
    {
        var pie = CreateRecipe("Pie", CreateLine("2 lemons", 2, null, "lemon"));
        var id = Guid.NewGuid();
        var joined = AddOnce(
            WithRecipe(ShoppingList.Empty, pie),
            id,
            CreateTypedEntry("3 lemons"),
            Noon
        )!;

        var again = AddOnce(joined, id, CreateTypedEntry("3 lemons"), Noon);

        await Assert.That(joined.Items.Single().Id).IsNotEqualTo(id);
        await Assert.That(joined.Items.Single().Contributions.Select(c => c.Id)).Contains(id);
        await Assert.That(again).IsNull();
    }

    [Test]
    public async Task Checking_or_deleting_an_item_the_list_does_not_have_gives_nothing()
    {
        var list = CreateListFromTyped("oat milk");

        await Assert.That(SetChecked(list, Guid.NewGuid(), true)).IsNull();
        await Assert.That(Delete(list, Guid.NewGuid())).IsNull();
    }
}
