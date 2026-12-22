using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.Foods;

/// <summary>The stored food catalogue and recipe search by food name.</summary>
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
        var foods = await Databases.QueryScalarAsync<long>(
            admin,
            """SELECT count(*) FROM "Foods" """
        );
        var names = await Databases.QueryScalarAsync<long>(
            admin,
            """SELECT count(*) FROM "FoodNames" """
        );
        var portions = await Databases.QueryScalarAsync<long>(
            admin,
            """SELECT count(*) FROM "FoodPortions" """
        );
        var mapped = await Databases.QueryScalarAsync<long>(
            admin,
            """SELECT count(*) FROM "Foods" WHERE "FdcId" IS NOT NULL"""
        );
        var nutrients = await Databases.QueryScalarAsync<string>(admin, NutrientsText);
        var loaded = await Databases.QueryScalarAsync<DateTime>(
            admin,
            """SELECT "LoadedAt" FROM "FoodSeedStates" """
        );
        var hash = await Databases.QueryScalarAsync<string>(
            admin,
            """SELECT "Hash" FROM "FoodSeedStates" """
        );

        await RunMigratorAgain();

        await Assert.That(foods).IsEqualTo(FoodSeed.Foods.Count);
        await Assert.That(names).IsEqualTo(FoodSeed.Foods.Sum(f => f.OtherNames.Count));
        await Assert.That(portions).IsEqualTo(FoodSeed.Foods.Sum(f => f.Portions.Count));
        await Assert.That(mapped).IsEqualTo(FoodSeed.Foods.Count(f => f.FdcId is not null));
        await Assert.That(hash).IsEqualTo(FoodSeed.Hash(FoodSeed.Foods));
        await Assert
            .That(await Databases.QueryScalarAsync<string>(admin, NutrientsText))
            .IsEqualTo(nutrients);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(admin, """SELECT count(*) FROM "Foods" """)
            )
            .IsEqualTo(foods);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    """SELECT count(*) FROM "FoodNames" """
                )
            )
            .IsEqualTo(names);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    """SELECT count(*) FROM "FoodPortions" """
                )
            )
            .IsEqualTo(portions);
        await Assert
            .That(
                await Databases.QueryScalarAsync<DateTime>(
                    admin,
                    """SELECT "LoadedAt" FROM "FoodSeedStates" """
                )
            )
            .IsEqualTo(loaded);
    }

    private const string NutrientsText = """
        SELECT coalesce(string_agg(concat_ws('|', "Id", "Calories", "Fat", "SaturatedFat", "Carbohydrate", "Fiber", "Sugars", "Protein", "Sodium"), ';' ORDER BY "Id"), '')
        FROM "Foods" WHERE "Calories" IS NOT NULL
        """;

    [Test]
    public async Task The_nutrients_read_back_from_Postgres_equal_the_seed_and_an_unknown_one_is_null()
    {
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var catalogue = await scope.ServiceProvider.GetRequiredService<IFoodCatalogue>().GetAsync();

        await Assert
            .That(catalogue.Foods.Select(f => (f.Id, f.Nutrients)))
            .IsEquivalentTo(FoodSeed.Foods.Select(f => (f.Id, f.Nutrients)));
        await Assert.That(FoodSeed.Foods.Count(f => f.Nutrients is not null)).IsGreaterThan(200);
        await Assert
            .That(catalogue.Foods.Where(f => f.Nutrients is { Sugars: null }).Select(f => f.Id))
            .IsEquivalentTo(
                FoodSeed.Foods.Where(f => f.Nutrients is { Sugars: null }).Select(f => f.Id)
            );
    }

    [Test]
    public async Task The_app_role_can_read_the_catalogue_and_cannot_change_it()
    {
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(await Databases.QueryScalarAsync<long>(app, """SELECT count(*) FROM "Foods" """))
            .IsEqualTo(FoodSeed.Foods.Count);
        await Assert
            .That(async () =>
                await Databases.Run(app, """DELETE FROM "Foods" WHERE "Id" = 'butter' """)
            )
            .Throws<Npgsql.PostgresException>();
    }

    [Test]
    public async Task The_app_role_can_read_the_portions_and_cannot_change_them()
    {
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    app,
                    """SELECT count(*) FROM "FoodPortions" """
                )
            )
            .IsEqualTo(FoodSeed.Foods.Sum(f => f.Portions.Count));
        await Assert
            .That(async () =>
                await Databases.Run(
                    app,
                    """UPDATE "FoodPortions" SET "Grams" = 1 WHERE "FoodId" = 'flour' """
                )
            )
            .Throws<Npgsql.PostgresException>();
        await Assert
            .That(async () =>
                await Databases.Run(app, """DELETE FROM "FoodPortions" WHERE "FoodId" = 'flour' """)
            )
            .Throws<Npgsql.PostgresException>();
    }

    [Test]
    public async Task The_catalogue_read_from_Postgres_carries_the_fdc_ids_and_portions_of_the_seed()
    {
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var catalogue = await scope.ServiceProvider.GetRequiredService<IFoodCatalogue>().GetAsync();

        var flour = catalogue.Find("flour")!;
        var seeded = FoodSeed.Foods.Single(f => f.Id == "flour");

        await Assert.That(flour.FdcId).IsEqualTo(seeded.FdcId).And.IsNotNull();
        await Assert.That(flour.Portions).IsEquivalentTo(seeded.Portions);
        await Assert.That(catalogue.Find("egg")!.Unsized).IsEqualTo("large");
        await Assert.That(catalogue.Find("salt")!.ScaleMode).IsEqualTo(ScaleMode.Sublinear);
        await Assert
            .That(catalogue.Foods.Select(f => (f.Id, f.ScaleMode)))
            .IsEquivalentTo(FoodSeed.Foods.Select(f => (f.Id, f.ScaleMode)));
        await Assert
            .That(catalogue.Foods.Where(f => f.Unsized is not null).Select(f => (f.Id, f.Unsized)))
            .IsEquivalentTo(
                FoodSeed.Foods.Where(f => f.Unsized is not null).Select(f => (f.Id, f.Unsized))
            );
        await Assert
            .That(catalogue.Foods.Sum(f => f.Portions.Count))
            .IsEqualTo(FoodSeed.Foods.Sum(f => f.Portions.Count));
    }

    [Test]
    public async Task A_search_by_another_name_finds_the_recipe_and_names_the_line()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var salad = CreateSampleRecipe("Potato Salad", ["1 kg potatoes", "2 green onions, sliced"]);
        await recipes.AddAsync(seeded.HouseholdA, salad, seeded.AccountA);
        await recipes.AddAsync(
            seeded.HouseholdA,
            CreateSampleRecipe("Rice", ["1 cup rice"]),
            seeded.AccountA
        );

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
        var salad = CreateSampleRecipe("Herb Dip", ["3 green onions"]);
        await recipes.AddAsync(seeded.HouseholdA, salad, seeded.AccountA);
        await ForgetFoodsAsStaleSeed(seeded.HouseholdA);

        await Assert.That(await recipes.SearchAsync(seeded.HouseholdA, "scallions", 50)).IsEmpty();
        await RunMigratorAgain();

        await Assert
            .That((await recipes.SearchAsync(seeded.HouseholdA, "scallions", 50)).Select(r => r.Id))
            .IsEquivalentTo([salad.Id]);
    }

    [Test]
    [NotInParallel("food-seed")]
    public async Task A_recipe_deleted_while_the_migrator_rebuilds_the_food_index_is_deleted_and_the_rebuild_finishes()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var doomed = CreateSampleRecipe("Doomed Dip", ["3 green onions"]);
        await recipes.AddAsync(seeded.HouseholdA, doomed, seeded.AccountA);
        await ForgetSeedHash();

        await using var deleter = await Databases.Open(System, Databases.AdminResource);
        await using var transaction = await deleter.BeginTransactionAsync();
        await Databases.Run(deleter, """LOCK TABLE "Recipes" IN ROW EXCLUSIVE MODE""");
        await Databases.Run(
            deleter,
            $"""SELECT 1 FROM "Recipes" WHERE "Id" = '{doomed.Id}' FOR UPDATE"""
        );
        var rebuild = RunMigratorAgain();
        await using var watcher = await Databases.Open(System, Databases.AdminResource);
        while (
            await Databases.QueryScalarAsync<long>(
                watcher,
                """
                SELECT count(*) FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query ~ 'LOCK TABLE|RecipeSearch'
                """
            ) == 0
            && !rebuild.IsCompleted
        )
        {
            await Task.Delay(100);
        }
        await Assert.That(rebuild.IsCompleted).IsFalse();
        await Databases.Run(deleter, $"""DELETE FROM "Recipes" WHERE "Id" = '{doomed.Id}'""");
        await transaction.CommitAsync();
        await rebuild.WaitAsync(TimeSpan.FromMinutes(2));

        await Assert.That(await recipes.ExistsAsync(seeded.HouseholdA, doomed.Id)).IsFalse();
        var stale = await Databases.QueryScalarAsync<long>(
            watcher,
            """SELECT count(*) FROM "FoodSeedStates" WHERE "Hash" = 'an older seed'"""
        );
        await Assert.That(stale).IsEqualTo(0);
    }

    private async Task ForgetSeedHash()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(admin, """UPDATE "FoodSeedStates" SET "Hash" = 'an older seed' """);
    }

    private async Task ForgetFoodsAsStaleSeed(Guid householdId)
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await using var transaction = await admin.BeginTransactionAsync();
        await Databases.Run(
            admin,
            $"""
            UPDATE "RecipeSearch"
            SET "FoodLineIds" = array[]::uuid[], "FoodNames" = array[]::text[],
                "FoodVector" = ''::tsvector, "FoodText" = ''
            WHERE "HouseholdId" = '{householdId}'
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

    private static Recipe CreateSampleRecipe(string title, string[] lines) =>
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
