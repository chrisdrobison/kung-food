using KungFood.Domain.Recipes;

namespace KungFood.Domain.Eaters;

/// <summary>
/// Where a recipe's matched foods meet what the eaters do not eat. Pure: the recipe's foods come from the catalogue matcher
/// (<see cref="RecipeFoods"/>), so a line it does not recognise never conflicts.
/// </summary>
public static class FoodConflicts
{
    /// <summary>Allergies first, then foods avoided; within each, by food name, then by eater name, ignoring case.</summary>
    public static IReadOnlyList<RecipeFoodConflict> FindConflicts(
        IReadOnlyList<LineFood> matched,
        IReadOnlyList<Eater> eaters
    )
    {
        if (matched.Count == 0)
            return [];

        var byFood = matched.ToLookup(m => m.Food.Id);
        return
        [
            .. eaters
                .SelectMany(
                    eater => eater.FoodExclusions.Where(x => byFood.Contains(x.FoodId)),
                    (eater, x) =>
                    {
                        var lines = byFood[x.FoodId].ToList();
                        return new RecipeFoodConflict(
                            eater.Id,
                            eater.Name,
                            x.FoodId,
                            lines[0].Food.Name,
                            x.Kind,
                            [.. lines.Select(l => l.LineId)]
                        );
                    }
                )
                .OrderBy(c => c.Kind)
                .ThenBy(c => c.FoodName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.FoodId, StringComparer.Ordinal)
                .ThenBy(c => c.EaterName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.EaterId),
        ];
    }

    public static bool HasConflict(IReadOnlyList<LineFood> matched, IReadOnlyList<Eater> eaters) =>
        matched.Count > 0
        && eaters.Any(e => e.FoodExclusions.Any(x => matched.Any(m => m.Food.Id == x.FoodId)));
}
