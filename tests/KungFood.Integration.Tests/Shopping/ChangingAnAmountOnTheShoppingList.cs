using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class ChangingAnAmountOnTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<ShoppingListView>> ChangeToCups(Caller who, Guid itemId) =>
        App.Send<Result<ShoppingListView>>(
            new ChangeShoppingItemAmount(who, itemId, 1, 3, 2, 3, "cup")
        );

    [Test]
    public async Task A_changed_amount_is_kept_with_the_sum_beside_it_and_the_household_is_told()
    {
        var sam = await App.CreateHouseholdAsync();
        var added = await App.AddByHand(sam, "200 g flour");

        var changed = await ChangeToCups(sam, added.Value.FindItem("flour").Item.Id);

        var flour = (await App.GetShoppingListAsync(sam)).FindItem("flour");
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Range(new Rational(1, 3), new Rational(2, 3), Unit.Cup));
        await Assert
            .That(flour.Needed!.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(200), Unit.Gram));
        await Assert.That(changed.Value.Version).IsEqualTo(2);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId))
            .Contains(new HouseholdNotice(sam.HouseholdId, LiveEntity.ShoppingList, 2));
    }

    [Test]
    public async Task Another_households_item_is_not_found_and_stays_as_it_was()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var added = await App.AddByHand(sam, "200 g flour");

        var refused = await ChangeToCups(alex, added.Value.FindItem("flour").Item.Id);

        await Assert.That(refused.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That((await App.GetShoppingListAsync(sam)).FindItem("flour").Needed).IsNull();
    }
}
