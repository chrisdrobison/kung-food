using System.Globalization;
using System.Text;
using KungFood.Domain.Recipes;

namespace KungFood.Testing;

/// <summary>
/// What the in-memory recipe repositories answer a search with: a case- and accent-insensitive substring over the title, the tags, the ingredient
/// lines, the notes and the steps, with the same match rule as the real search, and a line is found by any name of the food it is about.
/// It has no typo tolerance and no word forms; those are proved against real Postgres in the Integration tier.
/// </summary>
public static class RecipeSearchApproximation
{
    public static IReadOnlyList<RecipeListing> Search(
        IEnumerable<Recipe> recipes,
        string text,
        int limit,
        IReadOnlyList<string>? tagKeys = null
    )
    {
        var wanted = Fold(text);
        return
        [
            .. RecipeTagApproximation
                .Having(recipes, tagKeys)
                .Select(r => (Recipe: r, Found: Find(r, wanted, text)))
                .Where(f => f.Found is not null)
                .OrderBy(f => f.Found!.Rank)
                .ThenByDescending(f => f.Recipe.CreatedAt)
                .ThenBy(f => f.Recipe.Id)
                .Take(limit)
                .Select(f => new RecipeListing(
                    f.Recipe.Id,
                    f.Recipe.Title,
                    f.Recipe.CreatedAt,
                    Tags: f.Recipe.Tags,
                    Match: f.Found!.Match
                )),
        ];
    }

    private static Found? Find(Recipe recipe, string wanted, string text)
    {
        bool Has(string part) => Fold(part).Contains(wanted, StringComparison.Ordinal);

        if (Has(recipe.Title))
            return new Found(0, null);
        var tag = recipe.Tags.FirstOrDefault(Has);
        if (tag is not null)
            return new Found(1, new RecipeMatch(RecipeMatchKind.Tag, tag));
        var lines = recipe.IngredientGroups.SelectMany(g => g.Lines).ToList();
        var line = lines.FirstOrDefault(l => Has(l.Text))
            ?? (
                InMemoryFoodCatalogue.Seeded.Match(text) is { } food
                    ? lines.FirstOrDefault(l =>
                        InMemoryFoodCatalogue.Seeded.Match(l.Text, l.Food)?.Id == food.Id
                    )
                    : null
            );
        if (line is not null)
            return new Found(2, new RecipeMatch(RecipeMatchKind.Ingredient, line.Text));
        var note = recipe.Notes.FirstOrDefault(Has);
        if (note is not null)
            return new Found(
                3,
                new RecipeMatch(RecipeMatchKind.Note, RecipeSnippet.Of(note, text))
            );
        var step = recipe.StepGroups.SelectMany(g => g.Steps).FirstOrDefault(s => Has(s.Text));
        return step is null
            ? null
            : new Found(
                3,
                new RecipeMatch(RecipeMatchKind.Step, RecipeSnippet.Of(step.Text, text))
            );
    }

    private static string Fold(string text) =>
        new string([
            .. text.Trim()
                .Normalize(NormalizationForm.FormD)
                .Where(c =>
                    CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                ),
        ]).ToLowerInvariant();

    private sealed record Found(int Rank, RecipeMatch? Match);
}
