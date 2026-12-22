using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Domain.Text;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>
/// The names of the foods a recipe's lines are about, kept in the recipe's search row beside its document: for each matched line
/// its id and the folded names of its food (the food's name, then its other names), a weight C vector of their words, each once, and a trigram text of them.
/// </summary>
internal static class RecipeSearchFoods
{
    public static Task WriteAsync(
        KungFoodDbContext db,
        Guid householdId,
        Guid recipeId,
        IReadOnlyList<LineFood> matched,
        CancellationToken cancellationToken
    )
    {
        var lineIds = matched.Select(m => m.LineId).ToArray();
        var names = matched
            .Select(m => TextKey.BuildTextKey(string.Join(' ', m.Food.AllNames)))
            .ToArray();
        var text = string.Join('\n', names);
        // Each word once and weight C: a food's name must not outrank the line's own words or a title, however many names repeat it.
        var words = string.Join(' ', names.SelectMany(FoodKey.SplitWords).Distinct());
        return db.Database.ExecuteSqlAsync(
            $"""
            UPDATE "RecipeSearch"
            SET "FoodLineIds" = {lineIds}::uuid[],
                "FoodNames" = {names}::text[],
                "FoodVector" = setweight(to_tsvector('english', unaccent({words})), 'C'),
                "FoodText" = lower(unaccent({text}))
            WHERE "HouseholdId" = {householdId} AND "RecipeId" = {recipeId}
            """,
            cancellationToken
        );
    }
}
