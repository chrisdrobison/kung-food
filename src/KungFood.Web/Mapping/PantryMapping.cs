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

    public static PantryStockRecipesDetail ToDetail(
        this IReadOnlyList<PantryStockRecipe> recipes
    ) =>
        new([
            .. recipes.Select(r => new PantryStockRecipeItem(
                r.Listing.Id,
                r.Listing.Title,
                r.Listing.Photo?.ToDetail(),
                r.Listing.ShownMinutes,
                r.Shortfall.Missing,
                r.Shortfall.Substituted,
                r.Shortfall.Unrecognised
            )),
        ]);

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
                    l.Substitute,
                    l.Similar,
                    l.Low
                )),
            ],
            fit.UseSoon.ToDetail()
        );

    private static IReadOnlyList<FoodDueSoonDetail> ToDetail(
        this IReadOnlyList<FoodDueSoon> foods
    ) => [.. foods.Select(f => new FoodDueSoonDetail(f.Name, f.UseBy))];

    public static RecipePantryUseDetail ToDetail(this PantryUseProposal proposal) =>
        new([
            .. proposal.Rows.Select(r => new PantryUseRowDetail(
                r.StockId,
                r.FoodName,
                r.LocationName,
                r.Before.ToDetail(),
                r.After.ToDetail(),
                r.Estimate,
                r.Used is { } used ? ToDetail(RoundForDisplay(used)) : null
            )),
        ]);

    private static PantryStockValuesDetail ToDetail(this PantryStockValues values) =>
        new(
            Enum.Parse<Contracts.StockState>(values.State.ToString()),
            values.Amount is { } amount ? ToDetail(amount) : null,
            values.UseBy
        );

    /// <summary>The used quantity, rounded when too large for an amount.</summary>
    private static Quantity RoundForDisplay(Quantity used) =>
        used.Lo.Numerator <= long.MaxValue && used.Lo.Denominator <= long.MaxValue
            ? used
            : Quantity.Exact(PantryUseCalculator.RoundToThousandth(used.Lo), used.Unit);

    public static PantryPhotoProposalDetail ToDetail(this PantryPhotoProposal proposal) =>
        new(
            [
                .. proposal.Foods.Select(f => new ProposedPantryFoodDetail(
                    f.FoodId,
                    f.Name,
                    f.StockedIn
                )),
            ],
            proposal.NotMatched
        );

    public static PantryBarcodeLookupDetail ToDetail(this PantryBarcodeLookup lookup) =>
        new(
            lookup.Barcode,
            Enum.Parse<Contracts.PantryBarcodeSource>(lookup.Source.ToString()),
            lookup.Food is { } food
                ? new ProposedPantryFoodDetail(food.FoodId, food.Name, food.StockedIn)
                : null,
            lookup.ProductName
        );

    public static SubstituteSuggestionsDetail ToDetail(
        this IReadOnlyList<SubstituteSuggestion> suggestions
    ) =>
        new([
            .. suggestions.Select(s => new SubstituteSuggestionDetail(
                s.LineId,
                s.Foods,
                s.Sentence
            )),
        ]);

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
            request.Amount?.Unit,
            request.Name
        );

    public static MarkPantryFoodsOnHand ToCommand(
        this PantryPlacements request,
        Domain.Households.Caller caller
    ) =>
        new(
            caller,
            [
                .. (request.Entries ?? []).Select(e => new Domain.Pantry.PantryPlacement(
                    e.LocationId,
                    e.FoodId,
                    e.Barcode,
                    e.Name
                )),
            ]
        );

    public static SetPantryStocks ToCommand(
        this PantryStockUpdates request,
        Domain.Households.Caller caller
    ) =>
        new(
            caller,
            [
                .. (request.Entries ?? []).Select(e => new PantryStockInput(
                    e.StockId,
                    e.State.ToDomain(),
                    e.Amount?.Quantity?.Numerator,
                    e.Amount?.Quantity?.Denominator,
                    e.Amount?.Unit,
                    e.UseBy
                )),
            ]
        );

    public static SetPantryStockAmount ToCommand(
        this PantryStockAmountChange request,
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
            view.Name,
            Enum.Parse<Contracts.StockState>(view.Stock.State.ToString()),
            view.Stock.FoodId,
            view.Stock.Amount is { } amount ? ToDetail(amount) : null,
            view.Stock.UseBy
        );

    /// <summary>The amount, or null when its fraction exceeds 64-bit parts.</summary>
    private static PantryAmount? ToDetail(Quantity amount) =>
        amount.Lo.Numerator <= long.MaxValue && amount.Lo.Denominator <= long.MaxValue
            ? new PantryAmount(
                new Fraction((long)amount.Lo.Numerator, (long)amount.Lo.Denominator),
                amount.Unit?.Code
            )
            : null;
}
