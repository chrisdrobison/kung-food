using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ComparingShoppingLists
{
    private static IReadOnlyList<Guid> Compare(ShoppingList before, ShoppingList after) =>
        ShoppingListRules.FindChangedItems(before, after, Catalogue);

    private static Guid FindId(ShoppingList list, string foodId) =>
        list.Items.Single(i => i.FoodId == foodId).Id;

    private static ShoppingList AddTyped(ShoppingList list, params string[] texts) =>
        ShoppingListRules.Add(list, texts.Select(CreateTypedEntry), Noon);

    [Test]
    public async Task A_new_thing_is_changed_and_the_things_there_before_are_not()
    {
        var before = CreateListFromTyped("2 lemons");

        var after = AddTyped(before, "200 g flour");

        await Assert.That(Compare(before, after)).IsEquivalentTo([FindId(after, "flour")]);
    }

    [Test]
    public async Task A_thing_whose_sum_changed_is_changed()
    {
        var before = CreateListFromTyped("200 g flour");

        var after = AddTyped(before, "100 g flour");

        await Assert.That(Compare(before, after)).IsEquivalentTo([FindId(after, "flour")]);
    }

    [Test]
    public async Task A_recipes_share_replaced_by_an_equal_one_is_no_change()
    {
        var bread = CreateRecipe("Bread", CreateLine("200 g flour", 200, Unit.Gram, "flour"));
        var before = WithRecipe(ShoppingList.Empty, bread);

        var after = WithRecipe(before, bread);

        await Assert.That(after.Items.Single().Id).IsNotEqualTo(before.Items.Single().Id);
        await Assert.That(Compare(before, after)).IsEmpty();
    }

    [Test]
    public async Task A_ticked_thing_does_not_count_as_being_on_the_list()
    {
        var typed = CreateListFromTyped("200 g flour");
        var before = ShoppingListRules.SetChecked(typed, typed.Items[0].Id, true)!;

        var after = AddTyped(before, "200 g flour");

        await Assert.That(Compare(before, after)).IsEquivalentTo([after.Items[1].Id]);
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_compared_by_its_text()
    {
        var before = CreateListFromTyped("2 zorblax");

        var same = ShoppingListRules.Add(ShoppingList.Empty, [CreateTypedEntry("2 zorblax")], Noon);
        var another = AddTyped(before, "2 quibble");

        await Assert.That(Compare(before, same)).IsEmpty();
        await Assert.That(Compare(before, another)).IsEquivalentTo([another.Items[1].Id]);
    }

    [Test]
    public async Task A_changed_thing_made_again_under_a_new_id_is_found_in_the_later_list()
    {
        var bread = CreateRecipe("Bread", CreateLine("200 g flour", 200, Unit.Gram, "flour"));
        var withWeek = WithRecipe(ShoppingList.Empty, bread);

        var later = WithRecipe(withWeek, bread);

        await Assert
            .That(ShoppingListRules.FindSameItems(withWeek, [withWeek.Items[0].Id], later))
            .IsEquivalentTo([later.Items[0].Id]);
    }

    [Test]
    public async Task The_things_some_lines_need_are_grouped_by_aisle_each_with_its_amount_and_line_ids()
    {
        var bread = CreateRecipe(
            "Bread",
            CreateLine("200 g flour", 200, Unit.Gram, "flour"),
            CreateLine("2 zorblax", 2, null, "zorblax")
        );
        var cake = CreateRecipe("Cake", CreateLine("100 g flour", 100, Unit.Gram, "flour"));

        var things = ShoppingListRules.GroupThingsToBuy(
            [.. CreateShoppingEntries(bread), .. CreateShoppingEntries(cake)],
            Catalogue
        );

        var flour = things[0].Things.Single();
        await Assert.That(things[0].Aisle).IsEqualTo(Catalogue.Find("flour")!.Aisle);
        await Assert.That(flour.FoodId).IsEqualTo("flour");
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(300), Unit.Gram));
        await Assert
            .That(flour.LineIds)
            .IsEquivalentTo([
                bread.IngredientGroups[0].Lines[0].Id,
                cake.IngredientGroups[0].Lines[0].Id,
            ]);
        await Assert.That(things[1].Aisle).IsNull();
        await Assert
            .That(things[1].Things.Single().LineIds)
            .IsEquivalentTo([bread.IngredientGroups[0].Lines[1].Id]);
    }

    [Test]
    public async Task A_linked_recipes_line_is_named_by_its_own_id_and_a_line_used_twice_is_named_once()
    {
        var dough = WithYield(
            CreateRecipe("Pizza dough", CreateLine("500 g flour", 500, Unit.Gram, "flour")),
            4,
            "cups"
        );
        var link = CreateLine("2 cups pizza dough", 2, Unit.Cup, "pizza dough");
        var pizza = CreateRecipe(
            "Pizza",
            LinkLineToRecipe(link, dough),
            LinkLineToRecipe(link with { Id = Guid.NewGuid() }, dough)
        );

        var things = ShoppingListRules.GroupThingsToBuy(
            CreateShoppingEntries(pizza, [dough]),
            Catalogue
        );

        await Assert
            .That(things.Single().Things.Single().LineIds)
            .IsEquivalentTo([dough.IngredientGroups[0].Lines[0].Id]);
    }
}
