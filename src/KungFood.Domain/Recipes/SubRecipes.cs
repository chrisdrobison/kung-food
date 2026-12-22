namespace KungFood.Domain.Recipes;

/// <summary>The rules for an ingredient line that names another recipe of the household as what it uses.</summary>
public static class SubRecipes
{
    public const string NotInHousehold = "is not a recipe of this household";
    public const string Itself = "cannot be this recipe";
    public const string Loop = "already uses this recipe";

    /// <summary>
    /// Why recipe <paramref name="recipeId"/> may not use <paramref name="linkedId"/>, or null. <paramref name="links"/> are the household's
    /// stored links; the ones of <paramref name="recipeId"/> itself do not matter, because a way back to it never goes through them.
    /// </summary>
    public static string? ExplainRefusal(
        Guid recipeId,
        Guid linkedId,
        IReadOnlySet<Guid> householdRecipes,
        IReadOnlyList<SubRecipeLink> links
    )
    {
        if (linkedId == recipeId)
            return Itself;
        if (!householdRecipes.Contains(linkedId))
            return NotInHousehold;
        return Uses(linkedId, recipeId, links) ? Loop : null;
    }

    private static bool Uses(Guid from, Guid target, IReadOnlyList<SubRecipeLink> links)
    {
        var next = links.ToLookup(l => l.RecipeId, l => l.SubRecipeId);
        var seen = new HashSet<Guid> { from };
        var pending = new Stack<Guid>([from]);
        while (pending.TryPop(out var current))
            foreach (var used in next[current])
            {
                if (used == target)
                    return true;
                if (seen.Add(used))
                    pending.Push(used);
            }
        return false;
    }

    /// <summary>The recipes the recipe's lines use, once each.</summary>
    public static IReadOnlyList<Guid> ListUsedRecipeIds(Recipe recipe) =>
        [
            .. recipe
                .IngredientGroups.SelectMany(g => g.Lines)
                .Select(l => l.SubRecipeId)
                .OfType<Guid>()
                .Distinct(),
        ];

    /// <summary>The recipe without the links that <see cref="ExplainRefusal"/> would refuse. The lines keep their text.</summary>
    public static Recipe WithoutRefusedLinks(
        Recipe recipe,
        IReadOnlySet<Guid> householdRecipes,
        IReadOnlyList<SubRecipeLink> links
    ) =>
        recipe with
        {
            IngredientGroups =
            [
                .. recipe.IngredientGroups.Select(g =>
                    g with
                    {
                        Lines =
                        [
                            .. g.Lines.Select(l =>
                                l.SubRecipeId is { } id
                                && ExplainRefusal(recipe.Id, id, householdRecipes, links)
                                    is not null
                                    ? l with
                                    {
                                        SubRecipeId = null,
                                        SubRecipeTitle = null,
                                        SubRecipeYield = null,
                                    }
                                    : l
                            ),
                        ],
                    }
                ),
            ],
        };

    /// <summary>The recipe with the title and yield of each linked recipe on its lines; a line whose recipe is not among <paramref name="linked"/> loses the link.</summary>
    public static Recipe WithLinked(
        Recipe recipe,
        IReadOnlyDictionary<Guid, SubRecipeSummary> linked
    ) =>
        recipe with
        {
            IngredientGroups =
            [
                .. recipe.IngredientGroups.Select(g =>
                    g with
                    {
                        Lines =
                        [
                            .. g.Lines.Select(l =>
                                l.SubRecipeId is { } id
                                    ? linked.TryGetValue(id, out var found)
                                        ? l with
                                        {
                                            SubRecipeTitle = found.Title,
                                            SubRecipeYield = found.Yield,
                                        }
                                        : l with
                                        {
                                            SubRecipeId = null,
                                            SubRecipeTitle = null,
                                            SubRecipeYield = null,
                                        }
                                    : l
                            ),
                        ],
                    }
                ),
            ],
        };
}
