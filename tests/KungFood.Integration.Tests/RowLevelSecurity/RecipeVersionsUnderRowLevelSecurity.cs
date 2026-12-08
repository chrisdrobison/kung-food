using System.Numerics;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class RecipeVersionsUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Adding_and_replacing_a_recipe_each_write_a_version_with_who_and_when()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var replaced = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Better dressing",
                UpdatedAt = Saved.AddMinutes(5),
                Version = 2,
            },
            1,
            seeded.AccountB
        );

        var saves = await recipes.ListVersionsAsync(seeded.HouseholdA, recipe.Id);
        await Assert.That(replaced).IsTrue();
        await Assert.That(saves.Select(s => s.Version)).IsEquivalentTo([2, 1]);
        await Assert
            .That(saves.Select(s => s.SavedBy))
            .IsEquivalentTo([seeded.AccountB, seeded.AccountA]);
        await Assert
            .That(saves.Select(s => s.SavedAt.ToUnixTimeSeconds()))
            .IsEquivalentTo([Saved.AddMinutes(5).ToUnixTimeSeconds(), Saved.ToUnixTimeSeconds()]);
        var first = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 1);
        var second = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 2);
        await Assert.That(first!.Title).IsEqualTo("Dressing");
        await Assert.That(second!.Title).IsEqualTo("Better dressing");
    }

    [Test]
    public async Task A_refused_replace_writes_no_version()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        var stale = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Stale",
                Version = 4,
            },
            3,
            seeded.AccountA
        );
        var otherHousehold = await recipes.ReplaceAsync(
            seeded.HouseholdB,
            recipe with
            {
                Title = "Taken",
                Version = 2,
            },
            1,
            seeded.AccountB
        );

        var saves = await recipes.ListVersionsAsync(seeded.HouseholdA, recipe.Id);
        await Assert.That(stale).IsFalse();
        await Assert.That(otherHousehold).IsFalse();
        await Assert.That(saves.Select(s => s.Version)).IsEquivalentTo([1]);
    }

    [Test]
    public async Task Six_updates_from_the_same_version_leave_exactly_one_new_version()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var recipe = Dressing();
        await using (var setup = services.CreateAsyncScope())
            await setup
                .ServiceProvider.GetRequiredService<IRecipeRepository>()
                .AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(async n =>
                {
                    await using var scope = services.CreateAsyncScope();
                    return await scope
                        .ServiceProvider.GetRequiredService<IRecipeRepository>()
                        .ReplaceAsync(
                            seeded.HouseholdA,
                            recipe with
                            {
                                Title = $"Editor {n}",
                                Version = 2,
                            },
                            1,
                            seeded.AccountA
                        );
                })
        );

        await using var scoped = services.CreateAsyncScope();
        var saves = await scoped
            .ServiceProvider.GetRequiredService<IRecipeRepository>()
            .ListVersionsAsync(seeded.HouseholdA, recipe.Id);
        await Assert.That(saves.Select(s => s.Version)).IsEquivalentTo([2, 1]);
    }

    [Test]
    public async Task A_snapshot_gives_back_an_exact_third_a_range_and_a_numerator_beyond_a_long()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var huge = BigInteger.Pow(10, 30) + 7;
        var recipe = Dressing() with
        {
            IngredientGroups =
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Mixed",
                    [
                        new IngredientLine(
                            Guid.NewGuid(),
                            "1/3 cup oil",
                            Quantity.Exact(new Rational(1, 3), Unit.Cup),
                            "oil",
                            "cold"
                        ),
                        new IngredientLine(
                            Guid.NewGuid(),
                            "1/3 to 2/3 cup milk",
                            Quantity.Range(new Rational(1, 3), new Rational(2, 3), Unit.Cup),
                            "milk",
                            null
                        ),
                        new IngredientLine(
                            Guid.NewGuid(),
                            "a lot of sand",
                            Quantity.Exact(new Rational(huge, 3)),
                            "sand",
                            null
                        ),
                        new IngredientLine(Guid.NewGuid(), "salt", null, null, null),
                    ]
                ),
            ],
        };

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var snapshot = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 1);

        await Assert.That(snapshot!.IngredientGroups).IsEquivalentTo(recipe.IngredientGroups);
        await Assert.That(snapshot.StepGroups).IsEquivalentTo(recipe.StepGroups);
        var lines = snapshot.IngredientGroups.Single().Lines;
        await Assert
            .That(lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 3), Unit.Cup));
        await Assert.That(lines[1].Quantity!.Hi).IsEqualTo(new Rational(2, 3));
        await Assert.That(lines[2].Quantity!.Lo).IsEqualTo(new Rational(huge, 3));
        await Assert.That(lines[3].Quantity).IsNull();
        await Assert
            .That(snapshot.CreatedAt.ToUnixTimeSeconds())
            .IsEqualTo(recipe.CreatedAt.ToUnixTimeSeconds());
    }

    [Test]
    public async Task Another_households_versions_are_neither_listed_nor_read_and_a_filterless_query_sees_none()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);

        var listedByA = await recipes.ListVersionsAsync(seeded.HouseholdA, recipe.Id);
        var readByA = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 1);
        var listedByB = await recipes.ListVersionsAsync(seeded.HouseholdB, recipe.Id);

        await Assert.That(listedByA).IsEmpty();
        await Assert.That(readByA).IsNull();
        await Assert.That(listedByB.Select(s => s.Version)).IsEquivalentTo([1]);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    app,
                    "SELECT count(*) FROM \"RecipeVersions\" WHERE \"RecipeId\" = @id",
                    ("id", recipe.Id)
                )
            )
            .IsEqualTo(0L);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"RecipeVersions\" WHERE \"HouseholdId\" = @household",
                    ("household", seeded.HouseholdA)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task Deleting_a_recipe_takes_its_versions_with_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(admin, "DELETE FROM \"Recipes\" WHERE \"Id\" = @id", ("id", recipe.Id));

        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"RecipeVersions\" WHERE \"RecipeId\" = @id",
                    ("id", recipe.Id)
                )
            )
            .IsEqualTo(0L);
    }

    private static Recipe Dressing() =>
        new(
            Guid.NewGuid(),
            "Dressing",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Oil",
                    [
                        new IngredientLine(
                            Guid.NewGuid(),
                            "1/3 cup olive oil",
                            Quantity.Exact(new Rational(1, 3), Unit.Cup),
                            "olive oil",
                            null
                        ),
                    ]
                ),
            ],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Whisk.")])],
            Saved,
            Saved,
            1
        );
}
