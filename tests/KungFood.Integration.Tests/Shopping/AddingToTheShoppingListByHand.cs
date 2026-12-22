using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Foods;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Shopping;

public class AddingToTheShoppingListByHand
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Lines_typed_by_hand_are_kept_under_the_catalogues_aisles_with_their_amounts_and_the_unknown_ones_after_every_aisle()
    {
        var sam = await App.CreateHouseholdAsync();

        await App.AddByHand(sam, "unicorn glitter");
        await App.AddByHand(sam, "  2 lemons ");
        var added = await App.AddByHand(sam, "oat milk");

        var listed = await App.GetShoppingListAsync(sam);
        await Assert.That(added.Value.Version).IsEqualTo(3);
        await Assert
            .That(listed.Aisles.Select(a => a.Aisle?.ToString() ?? "none"))
            .IsEquivalentTo(["Produce", "Beverages", "none"], CollectionOrdering.Matching);
        var lemons = listed.FindItem("lemon");
        await Assert.That(lemons.Item.Contributions.Single().LineText).IsEqualTo("2 lemons");
        await Assert.That(lemons.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(2)));
        await Assert.That(listed.FindItem("oat-milk").Item.Text).IsEqualTo("Oat milk");
        await Assert.That(listed.FindItem("oat-milk").Amount.Parts).IsEmpty();
        var plain = listed.Aisles[^1].Items.Single().Item;
        await Assert.That(plain.FoodId).IsNull();
        await Assert.That(plain.Text).IsEqualTo("unicorn glitter");
    }

    [Test]
    public async Task A_line_of_a_food_a_recipe_already_put_on_the_list_joins_that_item()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.MakeRecipe(
            sam,
            "Pie",
            ShoppingScenes.CreateLine("2 lemons", 2, null, "lemon")
        );
        await App.AddRecipe(sam, pie);

        var added = await App.AddByHand(sam, "3 lemons");

        var lemons = added.Value.FindItem("lemon");
        await Assert.That(added.Value.GetItems().Count).IsEqualTo(1);
        await Assert.That(lemons.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(5)));
        await Assert.That(lemons.Item.Contributions.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(null, ShoppingTextProblem.Missing)]
    [Arguments("   ", ShoppingTextProblem.Missing)]
    [Arguments(ShoppingListRules.TextMaxLength + 1, ShoppingTextProblem.TooLong)]
    public async Task Text_the_rules_refuse_is_refused_with_its_problem_and_adds_nothing(
        object? typed,
        ShoppingTextProblem problem
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var text = typed is int length ? new string('a', length) : (string?)typed;

        var added = await App.AddByHand(sam, text);

        await Assert
            .That(added.Errors.OfType<ShoppingTextInvalid>().Single().Problem)
            .IsEqualTo(problem);
        await Assert.That((await App.GetShoppingListAsync(sam)).Aisles).IsEmpty();
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId)).IsEmpty();
    }

    [Test]
    public async Task An_item_added_twice_with_the_same_id_is_one_item_and_one_change()
    {
        var sam = await App.CreateHouseholdAsync();
        var id = Guid.NewGuid();

        var first = await App.AddByHand(sam, "oat milk", id.ToString());
        var again = await App.AddByHand(sam, "oat milk", id.ToString());

        await Assert.That(again.Value.GetItems().Count).IsEqualTo(1);
        await Assert.That(again.Value.GetItems().Single().Item.Id).IsEqualTo(id);
        await Assert.That(again.Value.Version).IsEqualTo(first.Value.Version);
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_item_added_with_an_id_can_be_checked_and_deleted_by_that_id()
    {
        var sam = await App.CreateHouseholdAsync();
        var id = Guid.NewGuid();
        await App.AddByHand(sam, "oat milk", id.ToString());

        var ticked = await App.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam, id, true)
        );
        var deleted = await App.Send<Result<ShoppingListView>>(new DeleteShoppingItem(sam, id));

        await Assert.That(ticked.Value.GetItems().Single().Item.Checked).IsTrue();
        await Assert.That(deleted.Value.GetItems()).IsEmpty();
    }

    [Test]
    public async Task A_line_that_joined_an_item_is_recognised_when_sent_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.MakeRecipe(
            sam,
            "Pie",
            ShoppingScenes.CreateLine("2 lemons", 2, null, "lemon")
        );
        await App.AddRecipe(sam, pie);
        var id = Guid.NewGuid();

        var first = await App.AddByHand(sam, "3 lemons", id.ToString());
        var again = await App.AddByHand(sam, "3 lemons", id.ToString());

        var lemons = again.Value.FindItem("lemon");
        await Assert.That(lemons.Item.Contributions.Count).IsEqualTo(2);
        await Assert.That(lemons.Amount.Parts.Single()).IsEqualTo(Quantity.Exact(new Rational(5)));
        await Assert.That(again.Value.Version).IsEqualTo(first.Value.Version);
    }

    [Test]
    public async Task Another_household_using_the_same_id_gets_its_own_item()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var id = Guid.NewGuid();

        await App.AddByHand(sam, "oat milk", id.ToString());
        var theirs = await App.AddByHand(alex, "flour", id.ToString());

        await Assert.That(theirs.Value.GetItems().Single().Item.Text).IsEqualTo("Flour");
        await Assert
            .That((await App.GetShoppingListAsync(sam)).GetItems().Single().Item.Text)
            .IsEqualTo("Oat milk");
        await Assert.That(theirs.Value.Version).IsEqualTo(1);
    }

    [Test]
    [Arguments("not-an-id")]
    [Arguments("")]
    [Arguments("00000000-0000-0000-0000-000000000000")]
    public async Task An_id_that_is_not_a_guid_is_refused_and_nothing_is_added(string itemId)
    {
        var sam = await App.CreateHouseholdAsync();

        var added = await App.AddByHand(sam, "oat milk", itemId);

        await Assert.That(added.HasError<ShoppingItemIdInvalid>()).IsTrue();
        await Assert.That((await App.GetShoppingListAsync(sam)).Aisles).IsEmpty();
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId)).IsEmpty();
    }
}
