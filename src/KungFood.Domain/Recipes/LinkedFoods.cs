using KungFood.Domain.Foods;

namespace KungFood.Domain.Recipes;

/// <summary>Which foods a recipe brings through the recipes its lines link to.</summary>
public static class LinkedFoods
{
    /// <summary>
    /// Adds to each linking line the foods of the recipe it links to, and of those that one links to at any depth. The line's own food
    /// comes first and is not repeated. <paramref name="lines"/> are in recipe order.
    /// </summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> IncludeLinkedFoods(
        IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> foodsByRecipe,
        IReadOnlyList<RecipeLineText> lines
    )
    {
        var linking = lines
            .Where(l => l.SubRecipeId is not null)
            .Select(l => l.RecipeId)
            .ToHashSet();
        if (linking.Count == 0)
            return foodsByRecipe;

        var linesByRecipe = lines.ToLookup(l => l.RecipeId);
        var all = new Dictionary<Guid, IReadOnlyList<LineFood>>(foodsByRecipe);
        foreach (var recipeId in linking)
        {
            var own = foodsByRecipe.GetValueOrDefault(recipeId, []).ToLookup(f => f.LineId);
            List<LineFood> included = [];
            foreach (var line in linesByRecipe[recipeId])
            {
                var ownFoods = own[line.LineId].ToList();
                included.AddRange(ownFoods);
                if (line.SubRecipeId is { } linked)
                    included.AddRange(
                        ListReachableFoods(linked, recipeId, linesByRecipe, foodsByRecipe)
                            .Where(food => ownFoods.TrueForAll(o => o.Food.Id != food.Id))
                            .Select(food => new LineFood(line.LineId, food))
                    );
            }
            if (included.Count > 0)
                all[recipeId] = included;
        }
        return all;
    }

    /// <summary>The foods of the linked recipe and of every recipe it reaches, each once, never going back to the outer recipe.</summary>
    private static IEnumerable<Food> ListReachableFoods(
        Guid linked,
        Guid outer,
        ILookup<Guid, RecipeLineText> linesByRecipe,
        IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> foodsByRecipe
    )
    {
        var visited = new HashSet<Guid> { outer };
        var waiting = new Queue<Guid>([linked]);
        List<Food> foods = [];
        while (waiting.TryDequeue(out var id))
        {
            if (!visited.Add(id))
                continue;
            foods.AddRange(foodsByRecipe.GetValueOrDefault(id, []).Select(f => f.Food));
            foreach (var line in linesByRecipe[id])
                if (line.SubRecipeId is { } next)
                    waiting.Enqueue(next);
        }
        return foods.DistinctBy(f => f.Id);
    }
}
