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

    private async Task<ProposedRecipe> ProposePickAsync(Caller who, PantryFirst setting) =>
        (
            await App.Send<Result<WeekProposal>>(
                new ProposeWeek(who, Week, [GetDay(1)], GetDay(0), [], PantryFirst: setting)
            )
        )
            .Value
            .Days[0]
            .Pick!;

    private async Task AddRecipesAsync(Caller who)
    {
        await App.CreateRecipeAsync(who, "Chicken and rice", "1 lb chicken breast", "1 cup rice");
        await App.CreateRecipeAsync(who, "Salmon and rice", "1 lb salmon", "1 cup rice");
    }

    private async Task StockFoodAsync(Caller who, string location, string food, StockState state)
    {
        var pantry = await App.GetPantryAsync(who);
        var place = pantry.Locations.FirstOrDefault(l => l.Name == location)
            ?? (await App.AddLocation(who, location)).Value.FindLocation(location);
        await App.Stock(who, place.Id, food, state);
    }

    [Test]
    public async Task A_food_that_is_have_or_low_in_any_location_is_on_hand_and_one_out_everywhere_is_to_buy()
    {
        var sam = await App.CreateHouseholdAsync();
        await AddRecipesAsync(sam);
        await StockFoodAsync(sam, "Freezer", "chicken-breast", StockState.Out);
        await StockFoodAsync(sam, "Shelf", "chicken-breast", StockState.Have);
        await StockFoodAsync(sam, "Shelf", "rice", StockState.Low);
        await StockFoodAsync(sam, "Freezer", "salmon", StockState.Out);

        var pick = await ProposePickAsync(sam, PantryFirst.Some);

        await Assert.That(pick.Title).IsEqualTo("Chicken and rice");
        await Assert.That(pick.Reasons).Contains("Pantry has the main foods");
    }

    [Test]
    public async Task Only_the_callers_own_household_pantry_counts()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.CreateHouseholdAsync();
        await AddRecipesAsync(sam);
        await StockFoodAsync(sam, "Shelf", "salmon", StockState.Have);
        await StockFoodAsync(sam, "Shelf", "rice", StockState.Have);
        await StockFoodAsync(robin, "Shelf", "chicken-breast", StockState.Have);
        await StockFoodAsync(robin, "Shelf", "rice", StockState.Have);

        var pick = await ProposePickAsync(sam, PantryFirst.Most);

        await Assert.That(pick.Title).IsEqualTo("Salmon and rice");
    }

    [Test]
    public async Task A_food_dated_in_time_brings_in_the_recipe_that_uses_it_and_the_pick_says_so()
    {
        var sam = await App.CreateHouseholdAsync();
        await AddRecipesAsync(sam);
        await StockFoodAsync(sam, "Shelf", "chicken-breast", StockState.Have);
        await StockFoodAsync(sam, "Shelf", "salmon", StockState.Have);
        await StockFoodAsync(sam, "Shelf", "rice", StockState.Have);
        var undated = await ProposePickAsync(sam, PantryFirst.Most);
        var (food, title) =
            undated.Title == "Chicken and rice"
                ? ("salmon", "Salmon and rice")
                : ("chicken-breast", "Chicken and rice");
        var id = (await App.GetPantryAsync(sam)).FindStock("Shelf", food).Stock.Id;
        await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, id, GetDay(1)));

        var pick = await ProposePickAsync(sam, PantryFirst.Most);
        var freely = await ProposePickAsync(sam, PantryFirst.Off);

        await Assert.That(pick.Title).IsEqualTo(title);
        await Assert
            .That(pick.Reasons.Any(r => r.StartsWith("Uses the ") && r.EndsWith(" by Tuesday")))
            .IsTrue();
        await Assert.That(freely.Reasons.Any(r => r.Contains(" by "))).IsFalse();
    }

    [Test]
    public async Task With_the_setting_off_the_pantry_is_not_looked_at_and_nothing_is_said_of_it()
    {
        var sam = await App.CreateHouseholdAsync();
        await AddRecipesAsync(sam);
        await StockFoodAsync(sam, "Shelf", "salmon", StockState.Have);
        await StockFoodAsync(sam, "Shelf", "rice", StockState.Have);

        var pick = await ProposePickAsync(sam, PantryFirst.Off);

        await Assert.That(pick.Reasons.Any(r => r.StartsWith("Pantry"))).IsFalse();
    }
}
