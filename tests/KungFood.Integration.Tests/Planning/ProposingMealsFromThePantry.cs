using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Application.Planning;
using KungFood.Domain.Households;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.Pantry;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Pantry.PantryScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class ProposingMealsFromThePantry
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<ProposedRecipe> Pick(Caller who, PantryFirst setting) =>
        (
            await App.Send<Result<WeekProposal>>(
                new ProposeWeek(who, Week, [Day(1)], Day(0), [], PantryFirst: setting)
            )
        )
            .Value
            .Days[0]
            .Pick!;

    private async Task Recipes(Caller who)
    {
        await App.Recipe(who, "Chicken and rice", "1 lb chicken breast", "1 cup rice");
        await App.Recipe(who, "Salmon and rice", "1 lb salmon", "1 cup rice");
    }

    private async Task Stocked(Caller who, string location, string food, StockState state)
    {
        var pantry = await App.Pantry(who);
        var place = pantry.Locations.FirstOrDefault(l => l.Name == location)
            ?? (await App.AddLocation(who, location)).Value.Location(location);
        await App.Stock(who, place.Id, food, state);
    }

    [Test]
    public async Task A_food_that_is_have_or_low_in_any_location_is_on_hand_and_one_out_everywhere_is_to_buy()
    {
        var sam = await App.NewHouseholdAsync();
        await Recipes(sam);
        await Stocked(sam, "Freezer", "chicken-breast", StockState.Out);
        await Stocked(sam, "Shelf", "chicken-breast", StockState.Have);
        await Stocked(sam, "Shelf", "rice", StockState.Low);
        await Stocked(sam, "Freezer", "salmon", StockState.Out);

        var pick = await Pick(sam, PantryFirst.Some);

        await Assert.That(pick.Title).IsEqualTo("Chicken and rice");
        await Assert.That(pick.Reasons).Contains("Pantry has the main foods");
    }

    [Test]
    public async Task Only_the_callers_own_household_pantry_counts()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.NewHouseholdAsync();
        await Recipes(sam);
        await Stocked(sam, "Shelf", "salmon", StockState.Have);
        await Stocked(sam, "Shelf", "rice", StockState.Have);
        await Stocked(robin, "Shelf", "chicken-breast", StockState.Have);
        await Stocked(robin, "Shelf", "rice", StockState.Have);

        var pick = await Pick(sam, PantryFirst.Most);

        await Assert.That(pick.Title).IsEqualTo("Salmon and rice");
    }

    [Test]
    public async Task A_food_dated_in_time_brings_in_the_recipe_that_uses_it_and_the_pick_says_so()
    {
        var sam = await App.NewHouseholdAsync();
        await Recipes(sam);
        await Stocked(sam, "Shelf", "chicken-breast", StockState.Have);
        await Stocked(sam, "Shelf", "salmon", StockState.Have);
        await Stocked(sam, "Shelf", "rice", StockState.Have);
        var undated = await Pick(sam, PantryFirst.Most);
        var (food, title) =
            undated.Title == "Chicken and rice"
                ? ("salmon", "Salmon and rice")
                : ("chicken-breast", "Chicken and rice");
        var id = (await App.Pantry(sam)).Stocked("Shelf", food).Stock.Id;
        await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, id, Day(1)));

        var pick = await Pick(sam, PantryFirst.Most);
        var freely = await Pick(sam, PantryFirst.Off);

        await Assert.That(pick.Title).IsEqualTo(title);
        await Assert
            .That(pick.Reasons.Any(r => r.StartsWith("Uses the ") && r.EndsWith(" by Tuesday")))
            .IsTrue();
        await Assert.That(freely.Reasons.Any(r => r.Contains(" by "))).IsFalse();
    }

    [Test]
    public async Task With_the_setting_off_the_pantry_is_not_looked_at_and_nothing_is_said_of_it()
    {
        var sam = await App.NewHouseholdAsync();
        await Recipes(sam);
        await Stocked(sam, "Shelf", "salmon", StockState.Have);
        await Stocked(sam, "Shelf", "rice", StockState.Have);

        var pick = await Pick(sam, PantryFirst.Off);

        await Assert.That(pick.Reasons.Any(r => r.StartsWith("Pantry"))).IsFalse();
    }
}
