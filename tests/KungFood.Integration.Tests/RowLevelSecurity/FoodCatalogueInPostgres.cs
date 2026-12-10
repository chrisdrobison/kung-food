using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

// The catalogue is shared reference data the migrator loads; the search finds a recipe by any name of a food on its lines.
public class FoodCatalogueInPostgres
{
    private const string Migrator = "migrator";

    private static readonly DateTimeOffset Day = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    [NotInParallel("food-seed")]
    public async Task The_seed_is_loaded_once_and_running_the_migrator_again_changes_nothing()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var foods = await Databases.Scalar<long>(admin, """SELECT count(*) FROM "Foods" """);
        var names = await Databases.Scalar<long>(admin, """SELECT count(*) FROM "FoodNames" """);
        var loaded = await Databases.Scalar<DateTime>(
            admin,
            """SELECT "LoadedAt" FROM "FoodSeedStates" """
        );
        var hash = await Databases.Scalar<string>(
            admin,
            """SELECT "Hash" FROM "FoodSeedStates" """
        );

        await RunMigratorAgain();

        await Assert.That(foods).IsEqualTo(FoodSeed.Foods.Count);
        await Assert.That(names).IsEqualTo(FoodSeed.Foods.Sum(f => f.OtherNames.Count));
        await Assert.That(hash).IsEqualTo(FoodSeed.Hash(FoodSeed.Foods));
        await Assert
            .That(await Databases.Scalar<long>(admin, """SELECT count(*) FROM "Foods" """))
            .IsEqualTo(foods);
        await Assert
            .That(await Databases.Scalar<long>(admin, """SELECT count(*) FROM "FoodNames" """))
            .IsEqualTo(names);
        await Assert
            .That(
                await Databases.Scalar<DateTime>(
                    admin,
                    """SELECT "LoadedAt" FROM "FoodSeedStates" """
                )
            )
            .IsEqualTo(loaded);
    }

    [Test]
    public async Task The_app_role_can_read_the_catalogue_and_cannot_change_it()
    {
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(await Databases.Scalar<long>(app, """SELECT count(*) FROM "Foods" """))
            .IsEqualTo(FoodSeed.Foods.Count);
        await Assert
            .That(async () =>
                await Databases.Run(app, """DELETE FROM "Foods" WHERE "Id" = 'butter' """)
            )
            .Throws<Npgsql.PostgresException>();
    }

    [Test]
    public async Task A_search_by_another_name_finds_the_recipe_and_names_the_line()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var salad = Sample("Potato Salad", ["1 kg potatoes", "2 green onions, sliced"]);
        await recipes.AddAsync(seeded.HouseholdA, salad, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, Sample("Rice", ["1 cup rice"]), seeded.AccountA);

        var found = await recipes.SearchAsync(seeded.HouseholdA, "scallions", 50);

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salad.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Ingredient, "2 green onions, sliced"));
    }

    [Test]
    [NotInParallel("food-seed")]
    public async Task A_recipe_saved_before_the_seed_changed_is_found_after_the_migrator_runs()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var salad = Sample("Herb Dip", ["3 green onions"]);
        await recipes.AddAsync(seeded.HouseholdA, salad, seeded.AccountA);
        await ForgetFoodsAsStaleSeed(seeded.HouseholdA);

        await Assert.That(await recipes.SearchAsync(seeded.HouseholdA, "scallions", 50)).IsEmpty();
        await RunMigratorAgain();

        await Assert
            .That((await recipes.SearchAsync(seeded.HouseholdA, "scallions", 50)).Select(r => r.Id))
            .IsEquivalentTo([salad.Id]);
    }

    private async Task ForgetFoodsAsStaleSeed(Guid householdId)
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await using var transaction = await admin.BeginTransactionAsync();
        await Databases.Run(
            admin,
            $"SELECT set_config('kungfood.household_id', '{householdId}', true)"
        );
        await Databases.Run(
            admin,
            """
            UPDATE "RecipeSearch"
            SET "FoodLineIds" = array[]::uuid[], "FoodNames" = array[]::text[],
                "FoodVector" = ''::tsvector, "FoodText" = ''
            """
        );
        await Databases.Run(admin, """UPDATE "FoodSeedStates" SET "Hash" = 'an older seed' """);
        await transaction.CommitAsync();
    }

    private async Task RunMigratorAgain()
    {
        System.App.ResourceNotifications.TryGetCurrentState(Migrator, out var before);
        var previousFinish = before!.Snapshot.StopTimeStamp;

        var result = await System.App.ResourceCommands.ExecuteCommandAsync(
            Migrator,
            KnownResourceCommands.StartCommand
        );
        await System.App.ResourceNotifications.WaitForResourceAsync(Migrator, e =>
            e.Snapshot.State?.Text == KnownResourceStates.Finished
            && e.Snapshot.StopTimeStamp > previousFinish
        );

        await Assert.That(result.Success).IsTrue();
    }

    private static Recipe Sample(string title, string[] lines) =>
        new(
            Guid.NewGuid(),
            title,
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [.. lines.Select(l => new IngredientLine(Guid.NewGuid(), l, null, null, null))]
                ),
            ],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Stir.")])],
            Day,
            Day,
            1
        );
}
