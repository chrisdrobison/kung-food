using KungFood.Domain.Recipes;

namespace KungFood.Domain.Cookbooks;

/// <summary>
/// The guards on what a model suggested as tags for a cookbook's recipes. Pure: nothing it names is trusted past the recipes that were
/// listed and the rules a tag follows. A tag no recipe is left for is dropped.
/// </summary>
public static class TagSuggestionReading
{
    public const int MaxHouseholdTags = 50;
    public const int MaxNewTags = 12;
    public const int MinOnNewTag = 2;
    public const int MaxNewPerRecipe = 3;
    public const int MaxTitleLength = 120;

    /// <param name="listed">The recipes the model was given, in the cookbook's order; number 1 is the first.</param>
    /// <param name="household">The household's tags, most used first.</param>
    public static IReadOnlyList<SuggestedTag> Read(
        IReadOnlyList<RecipeListing> listed,
        IReadOnlyList<RecipeTagCount> household,
        TagSuggestionAnswer answer
    )
    {
        var held = new Dictionary<string, (string Label, int Order)>();
        foreach (var (tag, order) in household.Select((t, at) => (t, at)))
            held.TryAdd(TagKey.BuildTagKey(tag.Label), (tag.Label, order));

        var groups = new List<(string Key, string Label, bool IsNew, SortedSet<int> Numbers)>();
        foreach (var tag in answer.Tags)
        {
            if (RecipeTags.FindNameFault(tag.Label) is not null)
                continue;
            var label = RecipeTags.Clean(tag.Label)!;
            var key = TagKey.BuildTagKey(label);
            var at = groups.FindIndex(g => g.Key == key);
            if (at < 0)
            {
                var own = held.TryGetValue(key, out var found);
                groups.Add((key, own ? found.Label : label, !own, []));
                at = groups.Count - 1;
            }
            groups[at].Numbers.UnionWith(tag.Recipes.Where(n => n >= 1 && n <= listed.Count));
        }

        var count = listed.Select(r => r.Tags?.Count ?? 0).ToArray();
        foreach (var group in groups)
        {
            group.Numbers.RemoveWhere(n =>
                (listed[n - 1].Tags ?? []).Any(t => TagKey.BuildTagKey(t) == group.Key)
            );
            group.Numbers.RemoveWhere(n => count[n - 1] >= RecipeTags.Max);
            foreach (var n in group.Numbers)
                count[n - 1]++;
        }

        var kept = groups
            .Where(g => g.IsNew ? g.Numbers.Count >= MinOnNewTag : g.Numbers.Count > 0)
            .ToList();
        var existing = kept.Where(g => !g.IsNew).OrderBy(g => held[g.Key].Order);
        var made = kept.Where(g => g.IsNew).Take(MaxNewTags);
        return
        [
            .. existing
                .Concat(made)
                .Select(g => new SuggestedTag(
                    g.Label,
                    g.IsNew,
                    [
                        .. g.Numbers.Select(n => new SuggestedTagRecipe(
                            listed[n - 1].Id,
                            listed[n - 1].Title
                        )),
                    ]
                )),
        ];
    }
}
