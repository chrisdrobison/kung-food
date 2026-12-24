using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>
/// What may be done to a household's pantry, as pure functions: each gives the new pantry and leaves the old one as it was
/// ([ADR 0079](../../../doc/decisions/0079-pantry-by-hand.md)).
/// </summary>
public static class PantryRules
{
    public const int NameMaxLength = 40;

    public const int ItemNameMaxLength = 100;

    /// <summary>The most an amount's numerator or denominator may be.</summary>
    public const long AmountPartMax = 1_000_000_000;

    /// <summary>The stock with that id, in whichever location; null when the pantry has none.</summary>
    public static PantryStock? FindStock(HouseholdPantry pantry, Guid stockId) =>
        pantry.Locations.SelectMany(l => l.Stock).FirstOrDefault(s => s.Id == stockId);

    /// <summary>The catalogue foods the household has: those at have or low in at least one location.</summary>
    public static IReadOnlySet<string> FindOnHandFoods(HouseholdPantry pantry) =>
        pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.State != StockState.Out)
            .Select(s => s.FoodId)
            .OfType<string>()
            .ToHashSet();

    /// <summary>The catalogue foods on hand of which no stock is have.</summary>
    public static IReadOnlySet<string> FindLowFoods(HouseholdPantry pantry) =>
        pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.FoodId is not null && s.State != StockState.Out)
            .GroupBy(s => s.FoodId!)
            .Where(g => g.All(s => s.State == StockState.Low))
            .Select(g => g.Key)
            .ToHashSet();

    /// <summary>The catalogue foods the pantry lists and has none of anywhere: every stock of each is out.</summary>
    public static IReadOnlySet<string> FindOutOfStockFoods(HouseholdPantry pantry) =>
        pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.FoodId is not null)
            .GroupBy(s => s.FoodId!)
            .Where(g => g.All(s => s.State == StockState.Out))
            .Select(g => g.Key)
            .ToHashSet();

    /// <summary>The categories people seldom list on a shopping list: they are to buy only when the pantry lists them as out.</summary>
    public static readonly IReadOnlySet<FoodCategory> NeverToBuy = new HashSet<FoodCategory>
    {
        FoodCategory.Spice,
        FoodCategory.OilOrFat,
        FoodCategory.BakingStaple,
    };

    /// <summary>
    /// Whether an own item on hand is what a line the catalogue does not know asks for: the line's food has the item's words.
    /// </summary>
    public static bool IsCoveredByOwnItem(
        string text,
        string? food,
        IReadOnlySet<string> ownOnHand
    ) =>
        ownOnHand.Count > 0
        && ownOnHand.Contains(FoodCatalogue.BuildHeadKey(RecipeFoods.ReadFoodText(text, food)));

    /// <summary>What the pantry says of a line whose catalogue food is <paramref name="food"/>, or null when the catalogue does not know it.</summary>
    public static LineFit JudgeLineFit(
        Food? food,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock,
        bool coveredByOwnItem = false
    ) =>
        food is null ? (coveredByOwnItem ? LineFit.OnHand : LineFit.Unrecognised)
        : onHand.Contains(food.Id) ? LineFit.OnHand
        : !NeverToBuy.Contains(food.Category) || outOfStock.Contains(food.Id) ? LineFit.ToBuy
        : LineFit.Staple;

    /// <summary>The name of a location, trimmed; null when nothing is left.</summary>
    public static string? CleanName(string? typed) =>
        string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    public static PantryProblem? FindNameProblem(string? typed) =>
        CleanName(typed) switch
        {
            null => PantryProblem.NameMissing,
            { Length: > NameMaxLength } => PantryProblem.NameTooLong,
            _ => null,
        };

    /// <summary>
    /// The amount a request states: false when it is not an exact fraction above 0 with parts of at most <see cref="AmountPartMax"/>, or
    /// its unit is not one we know. No numerator, denominator and unit at all is no amount, which is valid.
    /// </summary>
    public static bool TryParseAmount(
        long? numerator,
        long? denominator,
        string? unit,
        out Quantity? amount
    )
    {
        amount = null;
        if (numerator is null && denominator is null)
            return unit is null;
        if (
            numerator is not > 0
            || denominator is not > 0
            || numerator > AmountPartMax
            || denominator > AmountPartMax
        )
            return false;

        var known = unit is null ? null : Unit.Find(unit);
        if (unit is not null && known is null)
            return false;
        amount = Quantity.Exact(new Rational(numerator.Value, denominator.Value), known);
        return true;
    }

    /// <summary>
    /// What a request names to stock: a catalogue food by id, or the member's words. Words that are exactly a name of a catalogue food
    /// are that food.
    /// </summary>
    public static (PantryItem? Item, PantryProblem? Problem) ResolveItem(
        string? foodId,
        string? name,
        FoodCatalogue catalogue
    )
    {
        if ((foodId is null) == (name is null))
            return (null, PantryProblem.ItemNameInvalid);
        if (foodId is not null)
            return catalogue.Find(foodId) is null
                ? (null, PantryProblem.FoodUnknown)
                : (new PantryItem(foodId, null), null);
        if (CleanItemName(name!) is not { } clean)
            return (null, PantryProblem.ItemNameInvalid);
        return catalogue.FindByName(clean) is { } food
            ? (new PantryItem(food.Id, null), null)
            : (new PantryItem(null, clean), null);
    }

    /// <summary>
    /// Each placement with its words resolved by <see cref="ResolveItem"/>. Words that are a food another placement already puts in the
    /// location are left out, unless they carry a barcode to remember.
    /// </summary>
    public static (
        IReadOnlyList<PantryPlacement>? Placements,
        PantryProblem? Problem
    ) ResolvePlacements(IReadOnlyList<PantryPlacement> entries, FoodCatalogue catalogue)
    {
        var placed = entries
            .Where(e => e.FoodId is not null)
            .Select(e => (e.LocationId, e.FoodId!))
            .ToHashSet();
        List<PantryPlacement> resolved = [];
        foreach (var entry in entries)
        {
            var (item, problem) = ResolveItem(entry.FoodId, entry.Name, catalogue);
            if (item is null)
                return (null, problem);
            var named = entry.FoodId is null && item.FoodId is not null;
            if (named && !placed.Add((entry.LocationId, item.FoodId!)) && entry.Barcode is null)
                continue;
            resolved.Add(entry with { FoodId = item.FoodId, Name = item.OwnName });
        }
        return (resolved, null);
    }

    /// <summary>The words of an own item as they are kept, or null when they cannot name one.</summary>
    private static string? CleanItemName(string typed)
    {
        var clean = string.Join(
            ' ',
            typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );
        return
            clean.Length <= ItemNameMaxLength
            && !clean.Any(char.IsControl)
            && FoodKey.BuildFoodKey(clean).Length > 0
            ? clean
            : null;
    }

    /// <summary>The words of the own items that are have or low somewhere, each as its <see cref="FoodKey"/>.</summary>
    public static IReadOnlySet<string> FindOnHandOwnKeys(HouseholdPantry pantry) =>
        pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.State != StockState.Out && s.OwnName is not null)
            .Select(s => FoodKey.BuildFoodKey(s.OwnName!))
            .ToHashSet();

    /// <summary>Turns an own item into a catalogue food, keeping its state, amount and use-by day.</summary>
    public static PantryChange LinkStock(HouseholdPantry pantry, Guid stockId, string foodId)
    {
        if (
            FindStockLocation(pantry, stockId) is not { } location
            || location.Stock.Single(s => s.Id == stockId).OwnName is null
        )
            return PantryChange.Refused(PantryProblem.NoSuchStock);
        return location.Stock.Any(s => s.FoodId == foodId)
            ? PantryChange.Refused(PantryProblem.FoodAlreadyStocked)
            : ChangeStock(pantry, stockId, s => s with { FoodId = foodId, OwnName = null });
    }

    public static PantryChange AddLocation(HouseholdPantry pantry, Guid id, string? name)
    {
        if (FindNameProblem(name) is { } problem)
            return PantryChange.Refused(problem);
        var clean = CleanName(name)!;
        return IsNameTaken(pantry, clean, null)
            ? PantryChange.Refused(PantryProblem.NameTaken)
            : PantryChange.Kept(
                pantry with
                {
                    Locations = [.. pantry.Locations, new PantryLocation(id, clean, [])],
                }
            );
    }

    public static PantryChange RenameLocation(HouseholdPantry pantry, Guid id, string? name)
    {
        if (FindLocation(pantry, id) is not { } location)
            return PantryChange.Refused(PantryProblem.NoSuchLocation);
        if (FindNameProblem(name) is { } problem)
            return PantryChange.Refused(problem);
        var clean = CleanName(name)!;
        if (IsNameTaken(pantry, clean, id))
            return PantryChange.Refused(PantryProblem.NameTaken);
        return clean == location.Name
            ? PantryChange.Unchanged
            : PantryChange.Kept(ReplaceLocation(pantry, location with { Name = clean }));
    }

    /// <summary>The locations in the order given, which must name every location once.</summary>
    public static PantryChange Reorder(HouseholdPantry pantry, IReadOnlyList<Guid> order)
    {
        if (
            order.Count != pantry.Locations.Count
            || order.Distinct().Count() != order.Count
            || order.Any(id => FindLocation(pantry, id) is null)
        )
            return PantryChange.Refused(PantryProblem.OrderInvalid);
        return order.SequenceEqual(pantry.Locations.Select(l => l.Id))
            ? PantryChange.Unchanged
            : PantryChange.Kept(
                pantry with
                {
                    Locations = [.. order.Select(id => FindLocation(pantry, id)!)],
                }
            );
    }

    /// <summary>Takes a location off, and the stock in it with it.</summary>
    public static PantryChange RemoveLocation(HouseholdPantry pantry, Guid id) =>
        FindLocation(pantry, id) is null
            ? PantryChange.Refused(PantryProblem.NoSuchLocation)
            : PantryChange.Kept(
                pantry with
                {
                    Locations = [.. pantry.Locations.Where(l => l.Id != id)],
                }
            );

    public static PantryChange AddStock(
        HouseholdPantry pantry,
        Guid locationId,
        Guid stockId,
        string? foodId,
        StockState state,
        Quantity? amount,
        string? ownName = null
    )
    {
        if (FindLocation(pantry, locationId) is not { } location)
            return PantryChange.Refused(PantryProblem.NoSuchLocation);
        var added = new PantryStock(stockId, foodId, state, amount, OwnName: ownName);
        return location.Stock.Any(s => IsSameThing(s, added))
            ? PantryChange.Refused(PantryProblem.FoodAlreadyStocked)
            : PantryChange.Kept(
                ReplaceLocation(pantry, location with { Stock = [.. location.Stock, added] })
            );
    }

    public const int PlacementsMax = 100;

    /// <summary>
    /// Each food or own item in its location as have: added last when absent, low or out turned to have, an amount left as it is. All or
    /// nothing. A food twice for a location is refused; own items of the same words are one.
    /// </summary>
    public static PantryChange StockFoods(
        HouseholdPantry pantry,
        IReadOnlyList<PantryPlacement> placements,
        Func<Guid> newId
    )
    {
        if (
            placements.Count is 0 or > PlacementsMax
            || placements
                .Where(p => p.FoodId is not null)
                .GroupBy(p => (p.LocationId, p.FoodId))
                .Any(g => g.Count() > 1)
        )
            return PantryChange.Refused(PantryProblem.EntriesInvalid);
        if (placements.Any(p => FindLocation(pantry, p.LocationId) is null))
            return PantryChange.Refused(PantryProblem.NoSuchLocation);

        var locations = pantry.Locations.Select(location =>
        {
            var stock = location.Stock.ToList();
            foreach (var placement in placements.Where(p => p.LocationId == location.Id))
            {
                var wanted = new PantryStock(
                    Guid.Empty,
                    placement.FoodId,
                    StockState.Have,
                    null,
                    OwnName: placement.Name
                );
                var at = stock.FindIndex(s => IsSameThing(s, wanted));
                if (at < 0)
                    stock.Add(wanted with { Id = newId() });
                else
                    stock[at] = stock[at] with { State = StockState.Have };
            }
            return location with { Stock = stock };
        });
        var changed = pantry with { Locations = [.. locations] };
        return changed
            .Locations.Zip(pantry.Locations)
            .All(p => p.First.Stock.SequenceEqual(p.Second.Stock))
            ? PantryChange.Unchanged
            : PantryChange.Kept(changed);
    }

    public static PantryChange SetState(HouseholdPantry pantry, Guid stockId, StockState state) =>
        ChangeStock(pantry, stockId, s =>
            s.State == state
                ? s
                : s with
                {
                    State = state,
                    UseBy = state == StockState.Out ? null : s.UseBy,
                }
        );

    public static readonly DateOnly UseByFirst = new(2000, 1, 1);
    public static readonly DateOnly UseByLast = new(2100, 12, 31);

    /// <summary>Sets the day a stock should be used by, or clears it. A stock that is out has none to set.</summary>
    public static PantryChange SetUseBy(HouseholdPantry pantry, Guid stockId, DateOnly? useBy)
    {
        if (FindStockLocation(pantry, stockId) is not { } location)
            return PantryChange.Refused(PantryProblem.NoSuchStock);
        var stock = location.Stock.Single(s => s.Id == stockId);
        if (useBy is { } day && !IsUseByAllowed(day, stock.State))
            return PantryChange.Refused(PantryProblem.UseByInvalid);
        return ChangeStock(pantry, stockId, s => s.UseBy == useBy ? s : s with { UseBy = useBy });
    }

    private static bool IsUseByAllowed(DateOnly day, StockState state) =>
        day >= UseByFirst && day <= UseByLast && state != StockState.Out;

    /// <summary>
    /// For each catalogue food that is have or low somewhere: the soonest of its dates from <paramref name="today"/> on, and the last day
    /// it is on hand, which is none when a stock of it has no date.
    /// </summary>
    public static IReadOnlyDictionary<string, FoodUseBy> FindUseByDates(
        HouseholdPantry pantry,
        DateOnly today
    ) =>
        pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.State != StockState.Out && s.FoodId is not null)
            .GroupBy(s => s.FoodId!)
            .ToDictionary(
                g => g.Key,
                g => new FoodUseBy(
                    g.Where(s => s.UseBy >= today).Min(s => s.UseBy),
                    g.Any(s => s.UseBy is null) ? null : g.Max(s => s.UseBy)
                )
            );

    /// <summary>The days, today counted, in which a food is due soon.</summary>
    public const int DueSoonDays = 7;

    /// <summary>
    /// The catalogue foods that are have or low somewhere and whose soonest date from <paramref name="today"/> on falls in the next
    /// <see cref="DueSoonDays"/> days, today counted, each with that date.
    /// </summary>
    public static IReadOnlyDictionary<string, DateOnly> FindDueSoonFoods(
        HouseholdPantry pantry,
        DateOnly today
    ) =>
        FindUseByDates(pantry, today)
            .Where(f =>
                f.Value.Soonest is { } soonest && soonest.DayNumber - today.DayNumber < DueSoonDays
            )
            .ToDictionary(f => f.Key, f => f.Value.Soonest!.Value);

    public const int EntriesMax = 100;

    /// <summary>
    /// The state, amount and use-by day of each stock replaced by its entry. All or nothing: 1 to 100 entries, each stock once, each a stock
    /// of the pantry, with a day that is in range and not on a stock set to out.
    /// </summary>
    public static PantryChange SetStocks(
        HouseholdPantry pantry,
        IReadOnlyList<PantryStockEntry> entries
    )
    {
        if (
            entries.Count is 0 or > EntriesMax
            || entries.Select(e => e.StockId).Distinct().Count() != entries.Count
        )
            return PantryChange.Refused(PantryProblem.EntriesInvalid);
        if (entries.Any(e => FindStockLocation(pantry, e.StockId) is null))
            return PantryChange.Refused(PantryProblem.NoSuchStock);
        if (entries.Any(e => e.UseBy is { } day && !IsUseByAllowed(day, e.State)))
            return PantryChange.Refused(PantryProblem.UseByInvalid);

        var wanted = entries.ToDictionary(e => e.StockId);
        var changed = pantry with
        {
            Locations =
            [
                .. pantry.Locations.Select(l =>
                    l with
                    {
                        Stock =
                        [
                            .. l.Stock.Select(s =>
                                wanted.TryGetValue(s.Id, out var e)
                                    ? s with
                                    {
                                        State = e.State,
                                        Amount = e.Amount,
                                        UseBy = e.UseBy,
                                    }
                                    : s
                            ),
                        ],
                    }
                ),
            ],
        };
        return changed
            .Locations.Zip(pantry.Locations)
            .All(p => p.First.Stock.SequenceEqual(p.Second.Stock))
            ? PantryChange.Unchanged
            : PantryChange.Kept(changed);
    }

    public static PantryChange SetAmount(HouseholdPantry pantry, Guid stockId, Quantity? amount) =>
        ChangeStock(pantry, stockId, s =>
            Equals(s.Amount, amount) ? s : s with { Amount = amount }
        );

    /// <summary>Moves a stock to another location, keeping its state and amount, added last there.</summary>
    public static PantryChange MoveStock(HouseholdPantry pantry, Guid stockId, Guid locationId)
    {
        if (FindStockLocation(pantry, stockId) is not { } from)
            return PantryChange.Refused(PantryProblem.NoSuchStock);
        if (FindLocation(pantry, locationId) is not { } to)
            return PantryChange.Refused(PantryProblem.NoSuchLocation);
        if (from.Id == to.Id)
            return PantryChange.Unchanged;

        var stock = from.Stock.Single(s => s.Id == stockId);
        if (to.Stock.Any(s => IsSameThing(s, stock)))
            return PantryChange.Refused(PantryProblem.FoodAlreadyStocked);
        return PantryChange.Kept(
            pantry with
            {
                Locations =
                [
                    .. pantry.Locations.Select(l =>
                        l.Id == from.Id
                            ? l with
                            {
                                Stock = [.. l.Stock.Where(s => s.Id != stockId)],
                            }
                        : l.Id == to.Id ? l with { Stock = [.. l.Stock, stock] }
                        : l
                    ),
                ],
            }
        );
    }

    public static PantryChange RemoveStock(HouseholdPantry pantry, Guid stockId) =>
        FindStockLocation(pantry, stockId) is not { } location
            ? PantryChange.Refused(PantryProblem.NoSuchStock)
            : PantryChange.Kept(
                ReplaceLocation(
                    pantry,
                    location with
                    {
                        Stock = [.. location.Stock.Where(s => s.Id != stockId)],
                    }
                )
            );

    /// <summary>The pantry as it is read: stock by food name inside each location, locations in the household's order.</summary>
    public static PantryView BuildView(HouseholdPantry pantry, FoodCatalogue catalogue) =>
        new(
            [
                .. pantry.Locations.Select(location => new PantryLocationView(
                    location.Id,
                    location.Name,
                    [
                        .. location
                            .Stock.Select(stock => new PantryStockView(
                                stock,
                                stock.OwnName
                                    ?? catalogue.Find(stock.FoodId!)?.Name
                                    ?? stock.FoodId!
                            ))
                            .OrderBy(s => s.Name, StringComparer.InvariantCultureIgnoreCase)
                            .ThenBy(s => s.Stock.Id),
                    ]
                )),
            ],
            pantry.Version
        );

    /// <summary>Whether two stocks are the same food, or own items of the same words.</summary>
    private static bool IsSameThing(PantryStock one, PantryStock other) =>
        one.OwnName is null || other.OwnName is null
            ? one.FoodId is not null && one.FoodId == other.FoodId
            : FoodKey.BuildFoodKey(one.OwnName) == FoodKey.BuildFoodKey(other.OwnName);

    private static PantryChange ChangeStock(
        HouseholdPantry pantry,
        Guid stockId,
        Func<PantryStock, PantryStock> change
    )
    {
        if (FindStockLocation(pantry, stockId) is not { } location)
            return PantryChange.Refused(PantryProblem.NoSuchStock);
        var before = location.Stock.Single(s => s.Id == stockId);
        var after = change(before);
        return after == before
            ? PantryChange.Unchanged
            : PantryChange.Kept(
                ReplaceLocation(
                    pantry,
                    location with
                    {
                        Stock = [.. location.Stock.Select(s => s.Id == stockId ? after : s)],
                    }
                )
            );
    }

    private static PantryLocation? FindLocation(HouseholdPantry pantry, Guid id) =>
        pantry.Locations.FirstOrDefault(l => l.Id == id);

    private static PantryLocation? FindStockLocation(HouseholdPantry pantry, Guid stockId) =>
        pantry.Locations.FirstOrDefault(l => l.Stock.Any(s => s.Id == stockId));

    private static bool IsNameTaken(HouseholdPantry pantry, string name, Guid? except) =>
        pantry.Locations.Any(l =>
            l.Id != except
            && string.Equals(l.Name, name, StringComparison.InvariantCultureIgnoreCase)
        );

    private static HouseholdPantry ReplaceLocation(
        HouseholdPantry pantry,
        PantryLocation location
    ) =>
        pantry with
        {
            Locations = [.. pantry.Locations.Select(l => l.Id == location.Id ? location : l)],
        };
}
