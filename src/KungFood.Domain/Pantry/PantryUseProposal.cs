using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What the pantry might hold after a recipe is cooked: a row for each catalogue food of the recipe's lines that is have or low
/// somewhere, once, with the stock it would be taken from. Rows with a proposed change come first, then the others, each in recipe
/// order. Read only; the member decides ([ADR 0104](../../../doc/decisions/0104-what-is-left-after-cooking.md)).
/// </summary>
public sealed record PantryUseProposal(IReadOnlyList<PantryUseRow> Rows)
{
    private static readonly IReadOnlySet<FoodCategory> StepsDown = new HashSet<FoodCategory>
    {
        FoodCategory.Vegetable,
        FoodCategory.Fruit,
        FoodCategory.Meat,
        FoodCategory.Poultry,
        FoodCategory.Seafood,
    };

    public static PantryUseProposal Of(
        IEnumerable<IngredientLine> lines,
        Rational scale,
        HouseholdPantry pantry,
        FoodCatalogue catalogue
    )
    {
        var onHand = pantry
            .Locations.SelectMany(l => l.Stock.Select(s => (Location: l, Stock: s)))
            .Where(s => s.Stock.State != StockState.Out)
            .ToList();
        var rows = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Text))
            .Select(l => (Line: l, Food: catalogue.Match(l.Text, l.Food)))
            .Where(l => l.Food is not null)
            .GroupBy(l => l.Food!.Id)
            .Select(g =>
            {
                var chosen = onHand
                    .Where(s => s.Stock.FoodId == g.Key)
                    .OrderBy(s => s.Stock.UseBy is null)
                    .ThenBy(s => s.Stock.UseBy)
                    .Cast<(PantryLocation Location, PantryStock Stock)?>()
                    .FirstOrDefault();
                return chosen is { } found
                    ? RowOf(
                        found.Stock,
                        found.Location.Name,
                        g.First().Food!,
                        [
                            .. g.Select(l => new ShoppingLine(
                                l.Line.Quantity?.Scale(scale),
                                l.Line.Text
                            )),
                        ]
                    )
                    : null;
            })
            .OfType<PantryUseRow>()
            .ToList();
        return new PantryUseProposal([
            .. rows.Where(r => r.After != r.Before),
            .. rows.Where(r => r.After == r.Before),
        ]);
    }

    private static PantryUseRow RowOf(
        PantryStock stock,
        string locationName,
        Food food,
        IReadOnlyList<ShoppingLine> lines
    )
    {
        var before = new PantryStockValues(stock.State, stock.Amount, stock.UseBy);
        if (stock.Amount is not { } held)
            return new PantryUseRow(
                stock.Id,
                food.Name,
                locationName,
                before,
                StepsDown.Contains(food.Category) ? StepDown(before) : before,
                null,
                false
            );

        var use = PantryUse.Of(
            held,
            lines,
            [.. food.Portions.Select(p => p.ToWeightPortion())],
            food.Unsized
        );
        if (use is null)
            return new PantryUseRow(stock.Id, food.Name, locationName, before, before, null, false);
        var after =
            use.Left.Sign == 0 ? Out : before with { Amount = Quantity.Exact(use.Left, held.Unit) };
        return new PantryUseRow(
            stock.Id,
            food.Name,
            locationName,
            before,
            after,
            Quantity.Exact(use.Used, held.Unit),
            use.Estimate
        );
    }

    private static readonly PantryStockValues Out = new(StockState.Out, null, null);

    private static PantryStockValues StepDown(PantryStockValues before) =>
        before.State == StockState.Have ? before with { State = StockState.Low } : Out;
}
