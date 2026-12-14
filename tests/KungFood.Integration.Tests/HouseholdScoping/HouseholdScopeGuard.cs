using System.Text.RegularExpressions;
using KungFood.DataSources.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KungFood.Integration.Tests.HouseholdScoping;

/// <summary>
/// Query filters do not reach raw SQL and an entity with no filter reads every household's rows, so a new household table
/// or statement has to be caught here ([ADR 0065](../../../doc/decisions/0065-household-scoping-without-row-level-security.md)).
/// Needs no database, only the model and the source files.
/// </summary>
public class HouseholdScopeGuard
{
    // Statements allowed to touch a household table without naming "HouseholdId", by file.
    private static readonly Dictionary<string, string> NotScopedToOneHousehold = new()
    {
        ["Foods/FoodCatalogueLoader.cs"] =
            "The food reindex rebuilds the food columns of every household's recipes after the seed changed, run by the migrator with no household.",
    };

    [Test]
    public async Task Every_entity_of_household_data_has_a_query_filter_on_the_current_household()
    {
        var unfiltered = HouseholdEntities()
            .Where(type => !type.GetDeclaredQueryFilters().Any())
            .Select(type => type.DisplayName());

        await Assert
            .That(unfiltered)
            .IsEmpty()
            .Because(
                "An entity with a HouseholdId, and Household itself, needs a query filter on the context's current household (KungFoodDbContext.OnModelCreating); without one it reads every household's rows."
            );
    }

    [Test]
    public async Task The_entities_guarded_include_the_household_tables_the_model_has()
    {
        var names = HouseholdEntities().Select(type => type.GetTableName()).ToList();

        await Assert.That(names).Contains("Households");
        await Assert.That(names).Contains("Recipes");
        await Assert.That(names).Contains("ShoppingContributions");
        await Assert.That(names).DoesNotContain("Accounts");
        await Assert.That(names).DoesNotContain("Foods");
    }

    [Test]
    public async Task A_raw_statement_on_a_household_table_names_the_HouseholdId_column()
    {
        var tables = HouseholdEntities().Select(type => type.GetTableName()!).ToList();
        var statements = RawSqlStatements.InPostgresDataSource();

        var unscoped = statements
            .Where(s =>
                s.Text == "<not a literal>"
                || (
                    tables.Any(table => s.Text.Contains($"\"{table}\""))
                    && !NamesTheHousehold(s.Text)
                )
            )
            .Where(s => !NotScopedToOneHousehold.ContainsKey(s.File))
            .Select(s => $"{s.File}:{s.Line}");

        await Assert
            .That(unscoped)
            .IsEmpty()
            .Because(
                "A raw statement does not get the query filter. One that reads or writes a household table has to compare \"HouseholdId\" with a parameter (or insert it), or be listed in NotScopedToOneHousehold with its reason."
            );
        await Assert.That(statements.Count).IsGreaterThan(20);
    }

    [Test]
    public async Task Each_exemption_still_covers_a_statement_that_needs_it()
    {
        var tables = HouseholdEntities().Select(type => type.GetTableName()!).ToList();
        var statements = RawSqlStatements.InPostgresDataSource();

        var stale = NotScopedToOneHousehold.Keys.Where(file =>
            !statements.Any(s =>
                s.File == file
                && tables.Any(table => s.Text.Contains($"\"{table}\""))
                && !NamesTheHousehold(s.Text)
            )
        );

        await Assert.That(stale).IsEmpty();
    }

    // A join on the column alone does not scope a statement; the comparison with a parameter, or the inserted column, does.
    private static bool NamesTheHousehold(string sql) =>
        Regex.IsMatch(sql, "\"HouseholdId\"\\s*=\\s*\\{")
        || (
            Regex.IsMatch(sql, @"\bINSERT\s+INTO\b", RegexOptions.IgnoreCase)
            && sql.Contains("\"HouseholdId\"")
        );

    private static IEnumerable<IEntityType> HouseholdEntities()
    {
        using var db = new KungFoodDbContext(
            new DbContextOptionsBuilder<KungFoodDbContext>().UseNpgsql("Host=unused").Options
        );
        var model = db.GetService<IDesignTimeModel>().Model;
        return
        [
            .. model
                .GetEntityTypes()
                .Where(type =>
                    type.BaseType is null
                    && (
                        type.FindProperty("HouseholdId") is not null
                        || type.ClrType.Name == "Household"
                    )
                ),
        ];
    }
}
