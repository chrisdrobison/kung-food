using KungFood.Domain.Recipes;

namespace KungFood.Testing;

/// <summary>
/// What the in-memory recipe repositories answer the tag filter and the tag list with, by the same rules as the real queries:
/// a recipe has a tag when its <see cref="TagKey"/>s hold the key, and a tag's label is the one on its most recently created recipe.
/// </summary>
public static class RecipeTagApproximation
{
    public static IEnumerable<Recipe> Having(
        IEnumerable<Recipe> recipes,
        IReadOnlyList<string>? keys
    ) =>
        keys is null or { Count: 0 }
            ? recipes
            : recipes.Where(r =>
            {
                var held = RecipeTags.Keys(r.Tags);
                return keys.All(held.Contains);
            });

    public static IReadOnlyList<RecipeTagCount> Count(IEnumerable<Recipe> recipes) =>
        [
            .. recipes
                .SelectMany(r => r.Tags.Select(t => (Key: TagKey.Of(t), Label: t, Recipe: r)))
                .GroupBy(x => x.Key)
                .Select(g => new RecipeTagCount(
                    g.OrderByDescending(x => x.Recipe.CreatedAt)
                        .ThenBy(x => x.Recipe.Id)
                        .First()
                        .Label,
                    g.Count()
                ))
                .OrderByDescending(t => t.Count)
                .ThenBy(t => t.Label, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(t => t.Label, StringComparer.Ordinal),
        ];
}
