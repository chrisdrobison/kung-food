using KungFood.DataSources.Postgres.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Postgres.Foods;

/// <summary>
/// Loads the checked-in food seed into the catalogue tables and, when the seed or the matcher's rules changed since the recipes'
/// search documents were built, rebuilds their food names. Run by the migrator after the migrations, every time, and safe to run again.
/// </summary>
public static class FoodCatalogueLoader
{
    private const int SingleStateId = 1;

    public static async Task LoadFoodCatalogueAsync(
        this IHost host,
        CancellationToken cancellationToken = default
    )
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        var logger = scope
            .ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(FoodCatalogueLoader));

        var seed = FoodSeed.Foods;
        var catalogue = new FoodCatalogue(seed);
        var hash = FoodSeed.Hash(seed);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var changes = await UpsertAsync(db, seed, cancellationToken);
        var state = await db.FoodSeedStates.FindAsync([SingleStateId], cancellationToken);
        var reindexed = 0;
        if (state?.Hash != hash)
        {
            reindexed = await ReindexAsync(db, catalogue, cancellationToken);
            if (state is null)
                db.FoodSeedStates.Add(
                    new FoodSeedState
                    {
                        Id = SingleStateId,
                        Hash = hash,
                        LoadedAt = DateTimeOffset.UtcNow,
                    }
                );
            else
            {
                state.Hash = hash;
                state.LoadedAt = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Food catalogue: {Foods} foods, {Changed} written, {Reindexed} recipes reindexed",
            seed.Count,
            changes,
            reindexed
        );
    }

    private static async Task<int> UpsertAsync(
        KungFoodDbContext db,
        IReadOnlyList<Domain.Foods.Food> seed,
        CancellationToken cancellationToken
    )
    {
        var existing = (
            await db
                .Foods.Include(f => f.Names)
                .Include(f => f.Portions)
                .AsSplitQuery()
                .ToListAsync(cancellationToken)
        ).ToDictionary(f => f.Id);
        var inSeed = seed.Select(f => f.Id).ToHashSet();
        db.Foods.RemoveRange(existing.Values.Where(f => !inSeed.Contains(f.Id)));

        foreach (var food in seed)
        {
            if (!existing.TryGetValue(food.Id, out var row))
            {
                db.Foods.Add(
                    new Food
                    {
                        Id = food.Id,
                        Name = food.Name,
                        Category = food.Category,
                        Aisle = food.Aisle,
                        FdcId = food.FdcId,
                        Unsized = food.Unsized,
                        Names = [.. food.OtherNames.Select(Name)],
                        Portions = Portions(food),
                    }
                );
                continue;
            }

            row.Name = food.Name;
            row.Category = food.Category;
            row.Aisle = food.Aisle;
            row.FdcId = food.FdcId;
            row.Unsized = food.Unsized;
            var kept = row.Names.OrderBy(n => n.Position).Select(n => n.Name);
            if (!kept.SequenceEqual(food.OtherNames))
            {
                db.RemoveRange(row.Names);
                row.Names = [.. food.OtherNames.Select(Name)];
            }
            var portions = Portions(food);
            if (
                !row
                    .Portions.OrderBy(p => p.Position)
                    .SequenceEqual(portions, PortionComparer.Instance)
            )
            {
                db.RemoveRange(row.Portions);
                row.Portions = portions;
            }
        }
        return await db.SaveChangesAsync(cancellationToken);

        static FoodName Name(string name, int position) =>
            new() { Position = position, Name = name };

        static List<FoodPortion> Portions(Domain.Foods.Food food) =>
            [
                .. food.Portions.Select(
                    (p, position) =>
                        new FoodPortion
                        {
                            Position = position,
                            Measure = p.Measure,
                            Preparation = p.Preparation,
                            Amount = ExactDecimal.ToDecimal(p.Amount),
                            Grams = ExactDecimal.ToDecimal(p.Grams),
                            Source = p.Source,
                        }
                ),
            ];
    }

    // The tables are household data, held to row-level security even for their owner, so the three read or written here are released
    // for the rebuild and forced again before the transaction ends.
    private static async Task<int> ReindexAsync(
        KungFoodDbContext db,
        FoodCatalogue catalogue,
        CancellationToken cancellationToken
    )
    {
        // Writers of these tables take a recipe's row first; holding Recipes makes them wait here, not deadlock with the rebuild.
        await db.Database.ExecuteSqlRawAsync(
            """
            LOCK TABLE "Recipes" IN SHARE ROW EXCLUSIVE MODE;
            ALTER TABLE "RecipeIngredientGroups" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientLines" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSearch" NO FORCE ROW LEVEL SECURITY;
            """,
            cancellationToken
        );
        await db.Database.ExecuteSqlRawAsync(
            """
            UPDATE "RecipeSearch"
            SET "FoodLineIds" = array[]::uuid[], "FoodNames" = array[]::text[],
                "FoodVector" = ''::tsvector, "FoodText" = ''
            WHERE cardinality("FoodLineIds") > 0
            """,
            cancellationToken
        );

        var lines = await db
            .Database.SqlQuery<ReindexLine>(
                $"""
                SELECT g."HouseholdId", g."RecipeId", l."Id" AS "LineId", l."Text", l."Food"
                FROM "RecipeIngredientGroups" g
                JOIN "RecipeIngredientLines" l
                  ON l."HouseholdId" = g."HouseholdId" AND l."GroupId" = g."Id"
                ORDER BY g."HouseholdId", g."RecipeId", g."Position", l."Position"
                """
            )
            .ToListAsync(cancellationToken);

        var recipes = 0;
        foreach (var recipe in lines.GroupBy(l => (l.HouseholdId, l.RecipeId)))
        {
            var matched = RecipeFoods.MatchedLines(
                recipe.Select(l => (l.LineId, l.Text, l.Food)),
                catalogue
            );
            if (matched.Count == 0)
                continue;
            await RecipeSearchFoods.WriteAsync(
                db,
                recipe.Key.HouseholdId,
                recipe.Key.RecipeId,
                matched,
                cancellationToken
            );
            recipes++;
        }

        await db.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE "RecipeIngredientGroups" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientLines" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSearch" FORCE ROW LEVEL SECURITY;
            """,
            cancellationToken
        );
        return recipes;
    }
}
