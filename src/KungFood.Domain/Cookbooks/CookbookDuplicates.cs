using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Cookbooks;

/// <summary>Finds the recipes of one cookbook that look like the same dish, grouped.</summary>
public static class CookbookDuplicates
{
    /// <summary>The least share of title words two titles must have in common for recipes with similar foods.</summary>
    public const double TitleThreshold = 0.5;

    /// <summary>
    /// The groups of two or more recipes among <paramref name="recipeIds"/> that look alike, in the order of their first recipe.
    /// A recipe with no fingerprint is left out, and two recipes of a pair in <paramref name="different"/> are never linked to each other.
    /// </summary>
    public static IReadOnlyList<DuplicateGroup> Find(
        IReadOnlyList<Guid> recipeIds,
        IReadOnlyList<RecipeFingerprint> fingerprints,
        IReadOnlySet<RecipePair>? different = null
    )
    {
        var byId = fingerprints.GroupBy(f => f.Id).ToDictionary(g => g.Key, g => g.First());
        var recipes = recipeIds
            .Where(byId.ContainsKey)
            .Distinct()
            .Select(id => Prepared.FromFingerprint(byId[id]))
            .ToArray();

        var parent = Enumerable.Range(0, recipes.Length).ToArray();
        var linked = new List<(int A, int B, LookalikeReason Reason)>();
        for (var a = 0; a < recipes.Length; a++)
        for (var b = a + 1; b < recipes.Length; b++)
            if (
                different?.Contains(new RecipePair(recipes[a].Id, recipes[b].Id)) != true
                && FindLookalikeReason(recipes[a], recipes[b]) is { } reason
            )
            {
                linked.Add((a, b, reason));
                parent[FindRoot(parent, a)] = FindRoot(parent, b);
            }

        var reasons = linked
            .GroupBy(l => FindRoot(parent, l.A))
            .ToDictionary(g => g.Key, g => g.Select(l => l.Reason).Distinct().Order().ToArray());
        return
        [
            .. Enumerable
                .Range(0, recipes.Length)
                .GroupBy(i => FindRoot(parent, i))
                .Where(members => members.Count() > 1)
                .Select(members => new DuplicateGroup(
                    [.. members.Select(i => recipes[i].Id)],
                    reasons[members.Key]
                )),
        ];
    }

    private static LookalikeReason? FindLookalikeReason(Prepared a, Prepared b)
    {
        if (a.Source is not null && a.Source == b.Source)
            return LookalikeReason.SameSource;
        if (a.Title.Count > 0 && a.Title.SetEquals(b.Title))
            return LookalikeReason.MatchingNames;
        return
            ContentSimilarity.Compare(a.Title, a.Foods, b.Title, b.Foods, TitleThreshold)
                is not null
            ? LookalikeReason.SimilarContent
            : null;
    }

    private static int FindRoot(int[] parent, int i)
    {
        while (parent[i] != i)
            i = parent[i] = parent[parent[i]];
        return i;
    }

    private sealed record Prepared(
        Guid Id,
        string? Source,
        IReadOnlySet<string> Title,
        IReadOnlySet<string> Foods
    )
    {
        public static Prepared FromFingerprint(RecipeFingerprint f) =>
            new(
                f.Id,
                f.SourceUrl is { } url ? SourceUrls.Canonicalise(url) : null,
                ContentSimilarity.ExtractTitleWords(f.Title),
                ContentSimilarity.BuildFoodSet(f.Foods)
            );
    }
}
