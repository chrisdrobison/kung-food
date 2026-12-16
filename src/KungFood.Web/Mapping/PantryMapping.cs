using KungFood.Application.Pantry;
using KungFood.Contracts;
using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Web.Mapping;

internal static class PantryMapping
{
    public static PantryDetail ToDetail(this PantryView view) =>
        new(
            [
                .. view.Locations.Select(l => new PantryLocationDetail(
                    l.Id,
                    l.Name,
                    [.. l.Stock.Select(ToDetail)]
                )),
            ],
            view.Version
        );

    public static RecipePantryFitsDetail ToDetail(this PantryRecipeFits fits) =>
        new(
            fits.Stocked,
            [
                .. fits.Recipes.Select(r => new RecipePantryFitItem(
                    r.RecipeId,
                    r.Missing,
                    r.Substituted,
                    r.Unrecognised,
                    r.UseSoon.ToDetail()
                )),
            ]
        );

    public static RecipePantryFitDetail ToDetail(this RecipePantryFit fit) =>
        new(
            fit.Stocked,
            fit.Missing,
            fit.Substituted,
            fit.Unrecognised,
            [
                .. fit.Lines.Select(l => new RecipeLineFitDetail(
                    l.LineId,
                    Enum.Parse<Contracts.LineFit>(l.Fit.ToString()),
                    l.Substitute
                )),
            ],
            fit.UseSoon.ToDetail()
        );

    private static IReadOnlyList<FoodDueSoonDetail> ToDetail(
        this IReadOnlyList<FoodDueSoon> foods
    ) => [.. foods.Select(f => new FoodDueSoonDetail(f.Name, f.UseBy))];

    public static PantryPhotoProposalDetail ToDetail(this PantryPhotoProposal proposal) =>
        new(
            [
                .. proposal.Foods.Select(f => new PantryPhotoFoodDetail(
                    f.FoodId,
                    f.Name,
                    f.StockedIn
                )),
            ],
            proposal.NotMatched
        );

    public static StockPantryFood ToCommand(
        this NewPantryStock request,
        Domain.Households.Caller caller,
        Guid locationId
    ) =>
        new(
            caller,
            locationId,
            request.FoodId,
            request.State.ToDomain(),
            request.Amount?.Quantity?.Numerator,
            request.Amount?.Quantity?.Denominator,
            request.Amount?.Unit
        );

    public static StockFoodsInPantry ToCommand(
        this PantryPlacements request,
        Domain.Households.Caller caller
    ) =>
        new(
            caller,
            [
                .. (request.Entries ?? []).Select(e => new Domain.Pantry.PantryPlacement(
                    e.LocationId,
                    e.FoodId ?? ""
                )),
            ]
        );

    public static SetPantryStockAmount ToCommand(
        this PantryStockAmount request,
        Domain.Households.Caller caller,
        Guid stockId
    ) =>
        new(
            caller,
            stockId,
            request.Amount?.Quantity?.Numerator,
            request.Amount?.Quantity?.Denominator,
            request.Amount?.Unit
        );

    public static Domain.Pantry.StockState ToDomain(this Contracts.StockState state) =>
        Enum.Parse<Domain.Pantry.StockState>(state.ToString());

    private static PantryStockDetail ToDetail(PantryStockView view) =>
        new(
            view.Stock.Id,
            view.Stock.FoodId,
            view.Name,
            Enum.Parse<Contracts.StockState>(view.Stock.State.ToString()),
            view.Stock.Amount is { } amount ? ToDetail(amount) : null,
            view.Stock.UseBy
        );

    // An amount too large for a fraction of 64-bit parts is left out rather than shown wrong.
    private static PantryAmount? ToDetail(Quantity amount) =>
        amount.Lo.Numerator <= long.MaxValue && amount.Lo.Denominator <= long.MaxValue
            ? new PantryAmount(
                new Fraction((long)amount.Lo.Numerator, (long)amount.Lo.Denominator),
                amount.Unit?.Code
            )
            : null;
}
