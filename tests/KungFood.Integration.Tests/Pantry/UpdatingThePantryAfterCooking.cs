using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Pantry.PantryScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Pantry;

public class UpdatingThePantryAfterCooking
{
    private static readonly DateOnly Friday = new(2026, 12, 18);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static PantryStockInput CreateStockSetting(
        PantryUseRow row,
        PantryStockValues values
    ) =>
        new(
            row.StockId,
            values.State,
            values.Amount is { } a ? (long)a.Lo.Numerator : null,
            values.Amount is { } b ? (long)b.Lo.Denominator : null,
            values.Amount?.Unit?.Code,
            values.UseBy
        );

    [Test]
    public async Task A_proposal_changes_nothing_until_it_is_set_and_undo_sets_the_earlier_values_back()
    {
        var sam = await App.CreateHouseholdAsync();
        var fridge = (await App.AddLocation(sam, "Fridge")).Value.FindLocation("Fridge");
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.FindLocation("Cupboard");
        await App.Stock(sam, fridge.Id, "egg", StockState.Have, 12, 1, null);
        var thighs = (await App.Stock(sam, fridge.Id, "chicken-thigh"))
            .Value.FindStock("Fridge", "chicken-thigh")
            .Stock;
        await App.Stock(sam, cupboard.Id, "rice");
        await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, thighs.Id, Friday));
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Eggs and thighs",
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                new IngredientLineInput("2 eggs", 2, 1, null, "egg", null),
                                new IngredientLineInput(
                                    "4 chicken thighs",
                                    4,
                                    1,
                                    null,
                                    "chicken-thigh",
                                    null
                                ),
                                new IngredientLineInput("1 cup rice", 1, 1, "cup", "rice", null),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;
        var before = await App.GetPantryAsync(sam);

        var proposal = (
            await App.Send<Result<PantryUseProposal>>(new GetRecipePantryUse(sam, recipe.Id, 2, 1))
        ).Value;

        await Assert
            .That(proposal.Rows.Select(r => r.FoodName))
            .IsEquivalentTo(["Egg", "Chicken thigh", "Rice"], CollectionOrdering.Matching);
        await Assert.That(proposal.Rows[0].After.Amount).IsEqualTo(Quantity.Exact(8));
        await Assert
            .That(proposal.Rows[1].After)
            .IsEqualTo(new PantryStockValues(StockState.Low, null, Friday));
        await Assert.That(proposal.Rows[2].After).IsEqualTo(proposal.Rows[2].Before);
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(before.Version);

        var set = await App.Send<Result<PantryView>>(
            new SetPantryStocks(
                sam,
                [.. proposal.Rows.Take(2).Select(r => CreateStockSetting(r, r.After))]
            )
        );

        await Assert.That(set.IsSuccess).IsTrue();
        await Assert.That(set.Value.Version).IsEqualTo(before.Version + 1);
        await Assert
            .That(set.Value.FindStock("Fridge", "egg").Stock.Amount)
            .IsEqualTo(Quantity.Exact(8));
        await Assert
            .That(set.Value.FindStock("Fridge", "chicken-thigh").Stock.State)
            .IsEqualTo(StockState.Low);

        var undone = await App.Send<Result<PantryView>>(
            new SetPantryStocks(
                sam,
                [.. proposal.Rows.Take(2).Select(r => CreateStockSetting(r, r.Before))]
            )
        );

        await Assert.That(undone.Value.Version).IsEqualTo(before.Version + 2);
        var eggs = undone.Value.FindStock("Fridge", "egg").Stock;
        var back = undone.Value.FindStock("Fridge", "chicken-thigh").Stock;
        await Assert.That(eggs.Amount).IsEqualTo(Quantity.Exact(12));
        await Assert.That(back.State).IsEqualTo(StockState.Have);
        await Assert.That(back.UseBy).IsEqualTo(Friday);
    }

    [Test]
    public async Task Another_households_stock_or_recipe_is_refused_and_nothing_changes()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        var peas = (await App.Stock(sam, shelf.Id, "green-pea"))
            .Value.FindStock("Shelf", "green-pea")
            .Stock;
        var theirs = await App.CreateRecipeAsync(alex, "Peas", "1 cup green peas");
        var version = (await App.GetPantryAsync(sam)).Version;

        var set = await App.Send<Result<PantryView>>(
            new SetPantryStocks(alex, [new(peas.Id, StockState.Out, null, null, null, null)])
        );
        var read = await App.Send<Result<PantryUseProposal>>(
            new GetRecipePantryUse(sam, theirs.Id, null, null)
        );

        await Assert.That(set.HasError<NoSuchPantryStock>()).IsTrue();
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        var ours = await App.GetPantryAsync(sam);
        await Assert.That(ours.Version).IsEqualTo(version);
        await Assert
            .That(ours.FindStock("Shelf", "green-pea").Stock.State)
            .IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task A_scale_that_is_not_above_zero_is_refused_and_a_bad_amount_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        var rice = (await App.Stock(sam, shelf.Id, "rice")).Value.FindStock("Shelf", "rice").Stock;
        var recipe = await App.CreateRecipeAsync(sam, "Rice", "1 cup rice");
        var version = (await App.GetPantryAsync(sam)).Version;

        var scale = await App.Send<Result<PantryUseProposal>>(
            new GetRecipePantryUse(sam, recipe.Id, 0, 1)
        );
        var amount = await App.Send<Result<PantryView>>(
            new SetPantryStocks(sam, [new(rice.Id, StockState.Have, -1, 1, null, null)])
        );

        await Assert.That(scale.HasError<CookLogScaleInvalid>()).IsTrue();
        await Assert.That(amount.HasError<PantryAmountInvalid>()).IsTrue();
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(version);
    }
}
