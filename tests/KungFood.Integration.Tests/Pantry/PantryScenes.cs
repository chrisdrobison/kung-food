using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Pantry;

/// <summary>Pantry steps the tests share, through the bus.</summary>
internal static class PantryScenes
{
    public static async Task<PantryView> GetPantryAsync(this UseCaseSystem app, Caller who) =>
        (await app.Send<Result<PantryView>>(new GetPantry(who))).Value;

    public static Task<Result<PantryView>> AddLocation(
        this UseCaseSystem app,
        Caller who,
        string? name
    ) => app.Send<Result<PantryView>>(new AddPantryLocation(who, name));

    public static Task<Result<PantryView>> Stock(
        this UseCaseSystem app,
        Caller who,
        Guid locationId,
        string? foodId,
        StockState state = StockState.Have,
        long? numerator = null,
        long? denominator = null,
        string? unit = null
    ) =>
        app.Send<Result<PantryView>>(
            new StockPantryFood(who, locationId, foodId, state, numerator, denominator, unit)
        );

    public static PantryLocationView FindLocation(this PantryView view, string name) =>
        view.Locations.Single(l => l.Name == name);

    public static PantryStockView FindStock(this PantryView view, string location, string foodId) =>
        view.FindLocation(location).Stock.Single(s => s.Stock.FoodId == foodId);
}
