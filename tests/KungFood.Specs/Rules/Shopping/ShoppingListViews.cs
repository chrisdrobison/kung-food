using KungFood.Domain.Foods;
using KungFood.Domain.Shopping;
using TUnit.Assertions.Enums;
using static KungFood.Domain.Shopping.ShoppingListRules;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingListViews
{
    private static string[] GetItemNames(ShoppingListView view) =>
        [.. view.Aisles.Select(a => a.Aisle?.ToString() ?? "none")];

    [Test]
    public async Task Items_are_grouped_by_the_catalogues_aisles_in_its_order_with_unknown_items_last()
    {
        var list = CreateListFromTyped("unicorn glitter", "oat milk", "flour", "2 lemons", "milk");

        var view = BuildView(list, Catalogue);

        await Assert
            .That(GetItemNames(view))
            .IsEquivalentTo(
                ["Produce", "DairyAndEggs", "BakingAndSweeteners", "Beverages", "none"],
                CollectionOrdering.Matching
            );
        await Assert.That(view.Aisles[0].Aisle).IsEqualTo(FoodAisle.Produce);
        await Assert.That(view.Aisles[^1].Aisle).IsNull();
        await Assert.That(view.Aisles[^1].Items.Single().Item.Text).IsEqualTo("unicorn glitter");
    }

    [Test]
    public async Task Within_an_aisle_unchecked_items_come_first_then_checked_ones_each_by_name()
    {
        var list = CreateListFromTyped("lime", "banana", "apple", "lemon");
        var apple = list.Items.Single(i => i.FoodId == "apple").Id;
        var lemon = list.Items.Single(i => i.FoodId == "lemon").Id;
        list = SetChecked(SetChecked(list, apple, true)!, lemon, true)!;

        var view = BuildView(list, Catalogue);

        await Assert
            .That(view.Aisles.Single().Items.Select(i => i.Item.Text))
            .IsEquivalentTo(["Banana", "Lime", "Apple", "Lemon"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_list_nobody_used_reads_as_no_aisles_at_its_own_version()
    {
        var view = BuildView(ShoppingList.Empty with { Version = 7 }, Catalogue);

        await Assert.That(view.Aisles).IsEmpty();
        await Assert.That(view.Version).IsEqualTo(7);
    }
}
