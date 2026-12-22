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
    /// with nothing on hand leaves out nothing.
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
            var fit = PantryRules.JudgeLineFit(food, onHand, outOfStock);
            if (fit is not (LineFit.OnHand or LineFit.Staple))
                return false;
            if (!ids.TryGetValue(recipeId, out var left))
                ids[recipeId] = left = [];
            left.Add(line.Id);
            if (fit == LineFit.OnHand && named.TrueForAll(n => n.Name != food!.Name))
                named.Add(new LeftOutFood(food!.Name, !have.Contains(food.Id)));
            return true;
        }
    }
}
