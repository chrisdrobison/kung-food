using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;

namespace KungFood.Domain.Pantry;

/// <summary>How the pantry takes lines off a week's shopping list ([ADR 0108](../../../doc/decisions/0108-leave-the-pantry-off-a-weeks-list.md)).</summary>
public static class WeekPantry
{
    /// <summary>
    /// The lines of the week's recipes, in share order, that the pantry covers: those <see cref="PantryRules.JudgeLineFit"/> says are on
    /// hand or a staple. A line that is not covered and stands for a recipe in <paramref name="linked"/> has that recipe's lines judged
    /// too, one level only, and recorded under the outer recipe. Substitutes are not consulted and amounts are not compared. A pantry
    /// with no catalogue food on hand leaves out nothing.
    /// </summary>
    public static WeekLeftOut FindLeftOutLines(
        IEnumerable<Recipe> recipes,
        IReadOnlyDictionary<Guid, Recipe> linked,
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
        foreach (var recipe in recipes)
        foreach (var line in recipe.IngredientGroups.SelectMany(g => g.Lines))
        {
            if (LeaveOutIfCovered(recipe.Id, line))
                continue;
            if (ShoppingEntries.FindLinkedRecipe(line, linked) is { } inner)
                foreach (var innerLine in inner.IngredientGroups.SelectMany(g => g.Lines))
                    LeaveOutIfCovered(recipe.Id, innerLine);
        }
        return new WeekLeftOut(
            ids.ToDictionary(e => e.Key, e => (IReadOnlySet<Guid>)e.Value),
            named
        );

        bool LeaveOutIfCovered(Guid recipeId, IngredientLine line)
        {
            var food = catalogue.Match(line.Text, line.Food);
            var own =
                food is null && PantryRules.IsCoveredByOwnItem(line.Text, line.Food, ownOnHand)
                    ? FindOwnItem(pantry, line)
                    : null;
            var fit = PantryRules.JudgeLineFit(food, onHand, outOfStock, own is not null);
            if (fit is not (LineFit.OnHand or LineFit.Staple))
                return false;
            if (!ids.TryGetValue(recipeId, out var left))
                ids[recipeId] = left = [];
            left.Add(line.Id);
            if (fit != LineFit.OnHand)
                return true;
            var covering = own ?? new LeftOutFood(food!.Name, !have.Contains(food.Id));
            if (named.TrueForAll(n => n.Name != covering.Name))
                named.Add(covering);
            return true;
        }
    }

    /// <summary>The own item on hand that covers a line, as it is named in the list: under one that is have when there is one.</summary>
    private static LeftOutFood FindOwnItem(HouseholdPantry pantry, IngredientLine line)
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
