using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using static KungFood.Domain.Shopping.ShoppingListRules;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ChangingAnAmount
{
    private static readonly Quantity Kilo = Quantity.Exact(new Rational(1000), Unit.Gram);

    private static ShoppingItemView ViewItem(ShoppingList list) =>
        BuildView(list, Catalogue).Aisles.Single().Items.Single();

    private static ShoppingList ChangeOnlyItem(ShoppingList list, Quantity? amount) =>
        ChangeAmount(list, list.Items.Single().Id, amount)!;

    private static ShoppingList AddTyped(ShoppingList list, string text) =>
        Add(list, [CreateTypedEntry(text)], Noon);

    private static Domain.Recipes.Recipe CreateBread() =>
        CreateRecipe("Bread", CreateLine("200 g flour", 200, Unit.Gram, "flour"));

    private static Domain.Recipes.Recipe CreateDusting() =>
        CreateRecipe("Scones", CreateLine("flour for dusting", null, null, "flour"));

    [Test]
    public async Task A_changed_amount_is_the_items_amount_and_the_sum_is_what_is_needed()
    {
        var view = ViewItem(ChangeOnlyItem(CreateListFromTyped("200 g flour"), Kilo));

        await Assert.That(view.Amount.Parts.Single()).IsEqualTo(Kilo);
        await Assert.That(view.Amount.Estimate).IsFalse();
        await Assert
            .That(view.Needed!.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(200), Unit.Gram));
    }

    [Test]
    public async Task A_ticked_thing_takes_a_changed_amount_too()
    {
        var typed = CreateListFromTyped("200 g flour");
        var ticked = SetChecked(typed, typed.Items[0].Id, true)!;

        var view = ViewItem(ChangeOnlyItem(ticked, Kilo));

        await Assert.That(view.Amount.Parts.Single()).IsEqualTo(Kilo);
    }

    [Test]
    public async Task Clearing_the_amount_puts_the_sum_back_with_nothing_needed_beside_it()
    {
        var changed = ChangeOnlyItem(CreateListFromTyped("200 g flour"), Kilo);

        var view = ViewItem(ChangeOnlyItem(changed, null));

        await Assert
            .That(view.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(200), Unit.Gram));
        await Assert.That(view.Needed).IsNull();
    }

    [Test]
    public async Task An_item_that_is_not_on_the_list_has_no_amount_to_change()
    {
        var list = CreateListFromTyped("200 g flour");

        await Assert.That(ChangeAmount(list, Guid.NewGuid(), Kilo)).IsNull();
    }

    [Test]
    public async Task A_typed_line_with_an_amount_joining_the_item_brings_the_sum_back()
    {
        var changed = ChangeOnlyItem(CreateListFromTyped("200 g flour"), Kilo);

        var later = AddTyped(changed, "100 g flour");

        await Assert.That(ViewItem(later).Needed).IsNull();
        await Assert
            .That(ViewItem(later).Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(300), Unit.Gram));
    }

    [Test]
    public async Task A_line_without_an_amount_joining_or_leaving_the_item_keeps_the_changed_amount()
    {
        var changed = ChangeOnlyItem(CreateListFromTyped("200 g flour"), Kilo);
        var scones = CreateDusting();

        var joined = WithRecipe(changed, scones);
        var left = WithoutRecipe(joined, scones.Id);

        await Assert.That(joined.Items.Single().ChangedAmount).IsEqualTo(Kilo);
        await Assert.That(left.Items.Single().ChangedAmount).IsEqualTo(Kilo);
    }

    [Test]
    public async Task Taking_off_a_recipe_that_gave_an_amount_brings_the_sum_back()
    {
        var bread = CreateBread();
        var changed = ChangeOnlyItem(
            AddTyped(WithRecipe(ShoppingList.Empty, bread), "100 g flour"),
            Kilo
        );

        var later = WithoutRecipe(changed, bread.Id);

        await Assert.That(later.Items.Single().ChangedAmount).IsNull();
    }

    [Test]
    public async Task The_same_recipe_added_again_keeps_the_changed_amount_though_the_item_is_made_anew()
    {
        var bread = CreateBread();
        var changed = ChangeOnlyItem(WithRecipe(ShoppingList.Empty, bread), Kilo);

        var again = WithRecipe(changed, bread);

        await Assert.That(again.Items.Single().Id).IsNotEqualTo(changed.Items.Single().Id);
        await Assert.That(again.Items.Single().ChangedAmount).IsEqualTo(Kilo);
    }

    [Test]
    public async Task The_recipe_at_another_scale_brings_the_sum_back()
    {
        var bread = CreateBread();
        var changed = ChangeOnlyItem(WithRecipe(ShoppingList.Empty, bread), Kilo);

        var doubled = ReplaceRecipe(
            changed,
            bread.Id,
            CreateShoppingEntries(bread, new Rational(2)),
            Noon
        );

        await Assert.That(doubled.Items.Single().ChangedAmount).IsNull();
    }

    [Test]
    public async Task Several_recipes_put_back_as_they_were_keep_the_changed_amount()
    {
        var bread = CreateBread();
        var cake = CreateRecipe("Cake", CreateLine("100 g flour", 100, Unit.Gram, "flour"));
        var changed = ChangeOnlyItem(WithRecipe(WithRecipe(ShoppingList.Empty, bread), cake), Kilo);

        var again = ReplaceRecipes(
            changed,
            [(bread.Id, CreateShoppingEntries(bread)), (cake.Id, CreateShoppingEntries(cake))],
            Noon
        );

        await Assert.That(again.Items.Single().ChangedAmount).IsEqualTo(Kilo);
    }

    [Test]
    public async Task A_changed_thing_counts_as_changed_only_when_the_amount_to_buy_is_another()
    {
        var bread = CreateBread();
        var changed = ChangeOnlyItem(WithRecipe(ShoppingList.Empty, bread), Kilo);
        var another = CreateRecipe("Cake", CreateLine("100 g flour", 100, Unit.Gram, "flour"));

        var same = WithRecipe(changed, bread);
        var more = WithRecipe(changed, another);

        await Assert.That(FindChangedItems(changed, same, Catalogue)).IsEmpty();
        await Assert
            .That(FindChangedItems(changed, more, Catalogue))
            .IsEquivalentTo([more.Items.Single().Id]);
    }

    [Test]
    public async Task No_parts_and_no_unit_is_no_amount_which_puts_the_sum_back()
    {
        var valid = TryParseAmount(null, null, null, null, null, out var amount);

        await Assert.That(valid).IsTrue();
        await Assert.That(amount).IsNull();
    }

    [Test]
    public async Task A_fraction_is_read_exactly_and_two_make_a_range()
    {
        TryParseAmount(1, 3, null, null, "cup", out var exact);
        TryParseAmount(2, 1, 3, 1, null, out var range);
        TryParseAmount(1_000_000_000, 1_000_000_000, null, null, "g", out var largest);

        await Assert.That(exact).IsEqualTo(Quantity.Exact(new Rational(1, 3), Unit.Cup));
        await Assert.That(range).IsEqualTo(Quantity.Range(2, 3, null));
        await Assert.That(largest).IsEqualTo(Quantity.Exact(Rational.One, Unit.Gram));
    }

    [Test]
    [Arguments(0L, 1L, null, null, null)]
    [Arguments(-1L, 2L, null, null, null)]
    [Arguments(1L, 0L, null, null, null)]
    [Arguments(1L, null, null, null, null)]
    [Arguments(1_000_000_001L, 1L, null, null, null)]
    [Arguments(1L, 1_000_000_001L, null, null, null)]
    [Arguments(1L, 1L, null, null, "bushel")]
    [Arguments(3L, 1L, 2L, 1L, null)]
    [Arguments(1L, 1L, 2L, null, null)]
    [Arguments(1L, 1L, 1_000_000_001L, 1L, null)]
    [Arguments(null, null, 2L, 1L, null)]
    [Arguments(null, null, null, null, "g")]
    public async Task An_amount_that_is_not_valid_is_refused(
        long? numerator,
        long? denominator,
        long? toNumerator,
        long? toDenominator,
        string? unit
    )
    {
        var valid = TryParseAmount(
            numerator,
            denominator,
            toNumerator,
            toDenominator,
            unit,
            out var amount
        );

        await Assert.That(valid).IsFalse();
        await Assert.That(amount).IsNull();
    }
}
