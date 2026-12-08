using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class RecipesUnderRowLevelSecurity
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_recipe_keeps_its_order_and_an_exact_third_through_postgres()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Sample("Dressing");

        await recipes.AddAsync(seeded.HouseholdA, recipe);
        var read = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(read).IsNotNull();
        var lines = read!.IngredientGroups.SelectMany(g => g.Lines).ToList();
        await Assert
            .That(string.Join("|", read.IngredientGroups.Select(g => g.Name)))
            .IsEqualTo("Oil|Acid");
        await Assert
            .That(string.Join("|", lines.Select(l => l.Text)))
            .IsEqualTo("1/3 cup olive oil|1 1/2 tbsp lemon|salt");
        await Assert.That(lines[0].Quantity!.Lo).IsEqualTo(new Rational(1, 3));
        await Assert.That(lines[0].Quantity!.Unit).IsEqualTo(Unit.Cup);
        await Assert.That(lines[1].Quantity!.Lo).IsEqualTo(new Rational(3, 2));
        await Assert.That(lines[2].Quantity).IsNull();
        await Assert
            .That(string.Join("|", read.StepGroups.SelectMany(g => g.Steps.Select(s => s.Text))))
            .IsEqualTo("Whisk.|Taste.");
    }

    [Test]
    public async Task A_range_of_a_third_to_two_thirds_round_trips_exactly_and_the_database_refuses_a_backwards_one()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = new Recipe(
            Guid.NewGuid(),
            "Ranged",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [
                        new IngredientLine(
                            Guid.NewGuid(),
                            "1/3 to 2/3 cup milk",
                            Quantity.Range(new Rational(1, 3), new Rational(2, 3), Unit.Cup),
                            "milk",
                            null
                        ),
                    ]
                ),
            ],
            [],
            DateTimeOffset.UtcNow
        );

        await recipes.AddAsync(seeded.HouseholdA, recipe);
        var quantity = (await recipes.FindAsync(seeded.HouseholdA, recipe.Id))!
            .IngredientGroups.Single()
            .Lines.Single()
            .Quantity!;

        await Assert.That(quantity.Kind).IsEqualTo(QuantityKind.Range);
        await Assert.That(quantity.Lo).IsEqualTo(new Rational(1, 3));
        await Assert.That(quantity.Hi).IsEqualTo(new Rational(2, 3));
        await Assert.That(quantity.Unit).IsEqualTo(Unit.Cup);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(async () =>
                await Databases.Run(
                    admin,
                    "UPDATE \"RecipeIngredientLines\" SET \"QuantityToNumerator\" = 0 WHERE \"HouseholdId\" = @household",
                    ("household", seeded.HouseholdA)
                )
            )
            .Throws<Npgsql.PostgresException>();
    }

    [Test]
    public async Task A_repository_call_for_one_household_never_returns_the_others_recipes()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Sample("Chili");
        await recipes.AddAsync(seeded.HouseholdB, recipe);

        var asA = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);
        var listedByA = await recipes.ListAsync(seeded.HouseholdA);
        var listedByB = await recipes.ListAsync(seeded.HouseholdB);

        await Assert.That(asA).IsNull();
        await Assert.That(listedByA).IsEmpty();
        await Assert.That(listedByB.Select(r => r.Id)).IsEquivalentTo([recipe.Id]);
    }

    [Test]
    public async Task A_recipe_saved_for_a_household_lands_in_that_household_in_every_table()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Sample("Stew");

        await recipes.AddAsync(seeded.HouseholdA, recipe);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        foreach (
            var table in new[]
            {
                "Recipes",
                "RecipeIngredientGroups",
                "RecipeIngredientLines",
                "RecipeStepGroups",
                "RecipeSteps",
            }
        )
        {
            await Assert
                .That(
                    await Databases.Scalar<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @household",
                        ("household", seeded.HouseholdA)
                    )
                )
                .IsGreaterThan(0L);
            await Assert
                .That(
                    await Databases.Scalar<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @household",
                        ("household", seeded.HouseholdB)
                    )
                )
                .IsEqualTo(0L);
        }
    }

    private static Recipe Sample(string title) =>
        new(
            Guid.NewGuid(),
            title,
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
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Acid",
                    [
                        new IngredientLine(
                            Guid.NewGuid(),
                            "1 1/2 tbsp lemon",
                            Quantity.Exact(new Rational(3, 2), Unit.Tablespoon),
                            "lemon",
                            null
                        ),
                        new IngredientLine(Guid.NewGuid(), "salt", null, null, null),
                    ]
                ),
            ],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), "Whisk."), new Step(Guid.NewGuid(), "Taste.")]
                ),
            ],
            DateTimeOffset.UtcNow
        );
}
