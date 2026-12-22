using KungFood.Domain.Recipes;

namespace KungFood.Domain.Imports;

/// <summary>Finds the recipes a household already has that an import's draft looks like.</summary>
public static class DuplicateCheck
{
    /// <summary>The most duplicates an import reports.</summary>
    public const int MaxReported = 5;

    /// <summary>The most recipes of a household one import is compared with, newest first; older ones go unchecked.</summary>
    public const int RecipesCompared = 5000;

    /// <summary>
    /// The household's recipes that came from one of <paramref name="sourceUrls"/> or have nearly the draft's title and foods,
    /// same source first, then the most alike, at most <see cref="MaxReported"/>.
    /// </summary>
    public static IReadOnlyList<ImportDuplicate> Find(
        ImportDraft draft,
        IEnumerable<Uri> sourceUrls,
        IReadOnlyList<RecipeFingerprint> recipes
    )
    {
        var sources = sourceUrls.Select(SourceUrls.Canonicalise).ToHashSet();
        var title = ContentSimilarity.ExtractTitleWords(draft.Title);
        var foods = ContentSimilarity.BuildFoodSet(
            draft.IngredientGroups.SelectMany(group => group.Lines).Select(line => line.Food)
        );

        var found = new List<(ImportDuplicate Duplicate, double Titles, double Foods)>();
        foreach (var recipe in recipes)
        {
            if (recipe.SourceUrl is { } url && sources.Contains(SourceUrls.Canonicalise(url)))
            {
                found.Add((new(recipe.Id, recipe.Title, DuplicateReason.SameSource), 1, 1));
                continue;
            }

            if (
                ContentSimilarity.Compare(
                    title,
                    foods,
                    ContentSimilarity.ExtractTitleWords(recipe.Title),
                    ContentSimilarity.BuildFoodSet(recipe.Foods)
                )
                is var (titles, shared)
            )
                found.Add(
                    (new(recipe.Id, recipe.Title, DuplicateReason.SimilarContent), titles, shared)
                );
        }

        return
        [
            .. found
                .OrderBy(f => f.Duplicate.Reason)
                .ThenByDescending(f => f.Foods)
                .ThenByDescending(f => f.Titles)
                .ThenBy(f => f.Duplicate.Title, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(f => f.Duplicate.RecipeId)
                .Take(MaxReported)
                .Select(f => f.Duplicate),
        ];
    }
}
