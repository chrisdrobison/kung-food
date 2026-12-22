using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>How the pantry takes lines off a week's shopping list ([ADR 0108](../../../doc/decisions/0108-leave-the-pantry-off-a-weeks-list.md)).</summary>
public static class WeekPantry
{
    /// <summary>
    /// The lines of the week's recipes, in share order, that the pantry covers: those <see cref="PantryRules.JudgeLineFit"/> says are on
    /// hand or a staple. Substitutes are not consulted and amounts are not compared. A pantry with nothing on hand leaves out nothing.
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

        var ids = new Dictionary<Guid, HashSet<Guid>>();
        var named = new List<LeftOutFood>();
        foreach (var line in lines)
        {
            var food = catalogue.Match(line.Text, line.Food);
            var fit = PantryRules.JudgeLineFit(food, onHand, outOfStock);
            if (fit is not (LineFit.OnHand or LineFit.Staple))
                continue;
            if (!ids.TryGetValue(line.RecipeId, out var recipe))
                ids[line.RecipeId] = recipe = [];
            recipe.Add(line.LineId);
            if (fit == LineFit.OnHand && named.TrueForAll(n => n.Name != food!.Name))
                named.Add(new LeftOutFood(food!.Name, !have.Contains(food.Id)));
        }
        return new WeekLeftOut(
            ids.ToDictionary(e => e.Key, e => (IReadOnlySet<Guid>)e.Value),
            named
        );
    }
}
