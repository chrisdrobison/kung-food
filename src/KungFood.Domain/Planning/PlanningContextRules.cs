using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What an assistant reads before it plans a week: which of the household's facts to show, in what order, and how many
/// ([ADR 0127](../../../doc/decisions/0127-mcp-planning-context.md)). Ties break by name or title, then id.
/// </summary>
public static class PlanningContextRules
{
    public const int MaxRecipes = 40;
    public const int MaxPantry = 100;
    public const int MaxTags = 50;

    public static PlanningContext From(PlanningContextFacts facts)
    {
        var eaters = facts
            .Eaters.OrderBy(e => e.Name, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(e => e.Id)
            .Select(e => e.NameFoods(facts.Foods))
            .ToList();

        var titles = facts
            .Recipes.GroupBy(r => r.Id)
            .ToDictionary(g => g.Key, g => g.First().Title);
        var cooked = facts
            .LastCooked.Where(c => titles.ContainsKey(c.RecipeId))
            .OrderByDescending(c => c.LastCookedOn)
            .ThenBy(c => titles[c.RecipeId], StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(c => c.RecipeId)
            .ToList();
        var recipes = cooked
            .Take(MaxRecipes)
            .Select(c => BuildRecipe(c, titles[c.RecipeId], eaters, facts))
            .ToList();

        var food = ListPantryFoods(facts);
        var pantry = food.Take(MaxPantry).ToList();

        return new PlanningContext(
            facts.Plan.Monday,
            facts.Today,
            WeekProposer.FindEmptyDays(facts.Plan, facts.Today),
            eaters,
            recipes,
            cooked.Count - recipes.Count,
            pantry,
            food.Count - pantry.Count,
            [
                .. facts
                    .Tags.OrderByDescending(t => t.Count)
                    .ThenBy(t => t.Label, StringComparer.InvariantCultureIgnoreCase)
                    .ThenBy(t => t.Label, StringComparer.Ordinal)
                    .Take(MaxTags),
            ]
        );
    }

    private static PlanningRecipe BuildRecipe(
        RecipeLastCooked cooked,
        string title,
        IReadOnlyList<Eater> eaters,
        PlanningContextFacts facts
    )
    {
        var newest = facts
            .Verdicts.Where(v => v.RecipeId == cooked.RecipeId)
            .GroupBy(v => v.EaterId)
            .Select(g => (EaterId: g.Key, Said: g.OrderByDescending(v => v.CookedOn).ToList()))
            .Join(eaters, g => g.EaterId, e => e.Id, (g, e) => (Eater: e, g.Said))
            .ToList();
        return new PlanningRecipe(
            cooked.RecipeId,
            title,
            cooked.LastCookedOn,
            [
                .. eaters
                    .Join(newest, e => e.Id, n => n.Eater.Id, (_, n) => n)
                    .Select(n => new PlanningVerdict(
                        n.Eater.Id,
                        n.Said[0].Verdict,
                        n.Said[0].CookedOn
                    )),
            ],
            [
                .. newest
                    .Where(n =>
                        new ProposalVerdict(
                            cooked.RecipeId,
                            n.Eater.Id,
                            n.Eater.Name,
                            n.Said[0].Verdict,
                            n.Said.Count > 1 ? n.Said[1].Verdict : null
                        ).RefusedTwice
                    )
                    .Select(n => n.Eater.Id),
            ]
        );
    }

    private static List<PlanningFood> ListPantryFoods(PlanningContextFacts facts)
    {
        var useBy = PantryRules.FindUseByDates(facts.Pantry, facts.Today);
        var stock = facts.Pantry.Locations.SelectMany(l => l.Stock).ToList();
        return PantryRules
            .FindOnHandFoods(facts.Pantry)
            .Select(foodId => new PlanningFood(
                foodId,
                facts.Foods.Find(foodId)?.Name ?? foodId,
                !stock.Any(s => s.FoodId == foodId && s.State == StockState.Have),
                useBy[foodId].Soonest
            ))
            .OrderBy(f => f.UseBy is null)
            .ThenBy(f => f.UseBy)
            .ThenBy(f => f.Name, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(f => f.FoodId, StringComparer.Ordinal)
            .ToList();
    }
}
