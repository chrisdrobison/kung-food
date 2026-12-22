using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>How the pantry takes lines off a week's shopping list ([ADR 0108](../../../doc/decisions/0108-leave-the-pantry-off-a-weeks-list.md)).</summary>
public static class WeekPantry
{
    /// <summary>
    /// The lines of the week's recipes, in share order, that the pantry covers: those <see cref="PantryRules.JudgeLineFit"/> says are on
    /// hand or a staple. Substitutes are not consulted and amounts are not compared. A pantry with no catalogue food on hand leaves out
    /// nothing.
    /// </summary>
    public static WeekLeftOut FindLeftOutLines(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        HouseholdPantry pantry
    )
    {
        var onHand = PantryRules.FindOnHandFoods(pantry);
        if (onHand.Count == 0)
            return WeekLeftOut.Nothing;
        var outOfStock = PantryRules.FindOutOfStockFoods(pantry);
        var have = pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s => s.State == StockState.Have)
            .Select(s => s.FoodId)
            .ToHashSet();
        var ownOnHand = PantryRules.FindOnHandOwnKeys(pantry);

        var ids = new Dictionary<Guid, HashSet<Guid>>();
        var named = new List<LeftOutFood>();
        foreach (var line in lines)
        {
            var food = catalogue.Match(line.Text, line.Food);
            var own =
                food is null && PantryRules.IsCoveredByOwnItem(line.Text, line.Food, ownOnHand)
                    ? FindOwnItem(pantry, line)
                    : null;
            var fit = PantryRules.JudgeLineFit(food, onHand, outOfStock, own is not null);
            if (fit is not (LineFit.OnHand or LineFit.Staple))
                continue;
            if (!ids.TryGetValue(line.RecipeId, out var recipe))
                ids[line.RecipeId] = recipe = [];
            recipe.Add(line.LineId);
            if (fit != LineFit.OnHand)
                continue;
            var left = own ?? new LeftOutFood(food!.Name, !have.Contains(food.Id));
            if (named.TrueForAll(n => n.Name != left.Name))
                named.Add(left);
        }
        return new WeekLeftOut(
            ids.ToDictionary(e => e.Key, e => (IReadOnlySet<Guid>)e.Value),
            named
        );
    }

    /// <summary>The own item on hand that covers a line, as it is named in the list: under one that is have when there is one.</summary>
    private static LeftOutFood FindOwnItem(HouseholdPantry pantry, RecipeLineText line)
    {
        var key = FoodCatalogue.BuildHeadKey(RecipeFoods.ReadFoodText(line.Text, line.Food));
        var stock = pantry
            .Locations.SelectMany(l => l.Stock)
            .Where(s =>
                s.State != StockState.Out
                && s.OwnName is not null
                && FoodKey.BuildFoodKey(s.OwnName) == key
            )
            .OrderBy(s => s.State != StockState.Have)
            .First();
        return new LeftOutFood(stock.OwnName!, stock.State != StockState.Have);
    }
}
