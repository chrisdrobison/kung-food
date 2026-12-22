using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RecipesKeptApart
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
        var recipe = CreateSampleRecipe("Dressing");

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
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
    public async Task A_recipes_provenance_round_trips_survives_an_update_and_is_not_seen_by_another_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var provenance = new RecipeProvenance(
            new Uri("https://www.recipes.example/dressing?x=1"),
            ExtractionSource.Microdata,
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero),
            3
        );
        var recipe = CreateSampleRecipe("Dressing") with { Provenance = provenance };
        var byHand = CreateSampleRecipe("By hand");

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, byHand, seeded.AccountA);
        var replaced = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Better dressing",
                Version = 2,
                Provenance = null,
            },
            1,
            seeded.AccountA
        );

        var read = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);
        await Assert.That(replaced).IsTrue();
        await Assert.That(read!.Title).IsEqualTo("Better dressing");
        await Assert.That(read.Provenance!.SourceUrl).IsEqualTo(provenance.SourceUrl);
        await Assert.That(read.Provenance.Method).IsEqualTo(ExtractionSource.Microdata);
        await Assert.That(read.Provenance.ImportId).IsEqualTo(provenance.ImportId);
        await Assert
            .That(read.Provenance.ImportedAt.ToUnixTimeSeconds())
            .IsEqualTo(provenance.ImportedAt.ToUnixTimeSeconds());
        await Assert.That(read.Provenance.ParserVersion).IsEqualTo(3);
        await Assert
            .That((await recipes.FindAsync(seeded.HouseholdA, byHand.Id))!.Provenance)
            .IsNull();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdB, recipe.Id)).IsNull();
    }

    [Test]
    public async Task A_recipe_an_assistant_wrote_keeps_its_token_name_and_id_with_no_import_through_postgres_and_an_update()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var tokenId = Guid.NewGuid();
        var provenance = new RecipeProvenance(
            new Uri("https://cooks.example/stew"),
            ExtractionSource.AssistantSaved,
            null,
            new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero),
            2,
            AssistantTokenName: "Claude Code on my laptop",
            AssistantTokenId: tokenId
        );
        var recipe = CreateSampleRecipe("Stew") with { Provenance = provenance };
        var noAddress = CreateSampleRecipe("Soup") with
        {
            Provenance = provenance with { SourceUrl = null, AssistantTokenId = null },
        };

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, noAddress, seeded.AccountA);
        await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Better stew",
                Version = 2,
            },
            1,
            seeded.AccountA
        );

        var read = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);
        var soup = await recipes.FindAsync(seeded.HouseholdA, noAddress.Id);
        await Assert.That(read!.Title).IsEqualTo("Better stew");
        await Assert.That(read.Provenance!.Method).IsEqualTo(ExtractionSource.AssistantSaved);
        await Assert.That(read.Provenance.Kind).IsEqualTo(RecipeSourceKind.Assistant);
        await Assert.That(read.Provenance.ImportId).IsNull();
        await Assert.That(read.Provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(read.Provenance.AssistantTokenId).IsEqualTo(tokenId);
        await Assert.That(read.Provenance.SourceUrl).IsEqualTo(provenance.SourceUrl);
        await Assert
            .That(read.Provenance.ImportedAt.ToUnixTimeSeconds())
            .IsEqualTo(provenance.ImportedAt.ToUnixTimeSeconds());
        await Assert.That(soup!.Provenance!.SourceUrl).IsNull();
        await Assert.That(soup.Provenance.AssistantTokenId).IsNull();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdB, recipe.Id)).IsNull();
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
            new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero),
            1
        );

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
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
        var recipe = CreateSampleRecipe("Chili");
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);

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
        var recipe = CreateSampleRecipe("Stew");

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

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
                    await Databases.QueryScalarAsync<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @household",
                        ("household", seeded.HouseholdA)
                    )
                )
                .IsGreaterThan(0L);
            await Assert
                .That(
                    await Databases.QueryScalarAsync<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @household",
                        ("household", seeded.HouseholdB)
                    )
                )
                .IsEqualTo(0L);
        }
    }

    [Test]
    public async Task An_update_moves_reorders_and_deletes_rows_and_keeps_the_ids_it_names()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = CreateSampleRecipe("Dressing");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var oil = recipe.IngredientGroups[0];
        var acid = recipe.IngredientGroups[1];
        var lemon = acid.Lines[0];
        var salt = acid.Lines[1];
        var whisk = recipe.StepGroups[0].Steps[0];
        var newLine = new IngredientLine(Guid.NewGuid(), "pepper", null, null, null);
        var replacement = recipe with
        {
            Title = "Better dressing",
            IngredientGroups =
            [
                acid with
                {
                    Lines = [salt, newLine],
                },
                new IngredientGroup(Guid.NewGuid(), "Fresh", [lemon]),
            ],
            StepGroups = [new StepGroup(recipe.StepGroups[0].Id, null, [whisk])],
            UpdatedAt = recipe.UpdatedAt.AddMinutes(5),
            Version = 2,
        };

        var replaced = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            replacement,
            1,
            seeded.AccountA
        );

        var read = (await recipes.FindAsync(seeded.HouseholdA, recipe.Id))!;
        await Assert.That(replaced).IsTrue();
        await Assert.That(read.Title).IsEqualTo("Better dressing");
        await Assert.That(read.Version).IsEqualTo(2);
        await Assert.That(read.CreatedAt).IsEqualTo(recipe.CreatedAt);
        await Assert
            .That(string.Join("|", read.IngredientGroups.Select(g => g.Name)))
            .IsEqualTo("Acid|Fresh");
        await Assert
            .That(read.IngredientGroups.Select(g => string.Join(",", g.Lines.Select(l => l.Text))))
            .IsEquivalentTo(["salt,pepper", "1 1/2 tbsp lemon"]);
        await Assert.That(read.IngredientGroups[0].Id).IsEqualTo(acid.Id);
        await Assert.That(read.IngredientGroups[0].Lines[0].Id).IsEqualTo(salt.Id);
        await Assert.That(read.IngredientGroups[1].Lines[0].Id).IsEqualTo(lemon.Id);
        await Assert
            .That(read.IngredientGroups[1].Lines[0].Quantity!.Lo)
            .IsEqualTo(new Rational(3, 2));
        await Assert
            .That(read.StepGroups.Single().Steps.Select(s => s.Id))
            .IsEquivalentTo([whisk.Id]);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"RecipeIngredientGroups\" WHERE \"Id\" = @id",
                    ("id", oil.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task An_update_from_a_stale_version_changes_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = CreateSampleRecipe("Chili");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        var replaced = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Stale",
                IngredientGroups = [],
                StepGroups = [],
                Version = 4,
            },
            3,
            seeded.AccountA
        );

        var read = (await recipes.FindAsync(seeded.HouseholdA, recipe.Id))!;
        await Assert.That(replaced).IsFalse();
        await Assert.That(read.Title).IsEqualTo("Chili");
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(read.IngredientGroups.Count).IsEqualTo(2);
        await Assert.That(read.StepGroups.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Two_updates_from_the_same_version_let_exactly_one_win()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var recipe = CreateSampleRecipe("Chili");
        await using (var setup = services.CreateAsyncScope())
            await setup
                .ServiceProvider.GetRequiredService<IRecipeRepository>()
                .AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        var outcomes = await Task.WhenAll(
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

        await Assert.That(outcomes.Count(won => won)).IsEqualTo(1);
    }

    [Test]
    public async Task An_update_through_another_household_changes_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = CreateSampleRecipe("Chili");
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);

        var replaced = await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Taken",
                IngredientGroups = [],
                StepGroups = [],
                Version = 2,
            },
            1,
            seeded.AccountA
        );

        var read = (await recipes.FindAsync(seeded.HouseholdB, recipe.Id))!;
        await Assert.That(replaced).IsFalse();
        await Assert.That(read.Title).IsEqualTo("Chili");
        await Assert.That(read.IngredientGroups.Count).IsEqualTo(2);
        await Assert.That(read.Version).IsEqualTo(1);
    }

    [Test]
    public async Task The_duplicate_check_reads_only_the_households_own_recipes_with_their_foods_and_source_and_honours_the_limit()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var source = new Uri("https://www.recipes.example/dressing?x=1");
        var mine = CreateSampleRecipe("Dressing") with
        {
            Provenance = new RecipeProvenance(
                source,
                ExtractionSource.JsonLd,
                Guid.NewGuid(),
                new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero),
                1
            ),
        };
        var older = CreateSampleRecipe("Older") with { CreatedAt = mine.CreatedAt.AddDays(-1) };
        await recipes.AddAsync(seeded.HouseholdA, mine, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, older, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, CreateSampleRecipe("Theirs"), seeded.AccountB);

        var all = await recipes.ListFingerprintsAsync(seeded.HouseholdA, 100);
        var newest = await recipes.ListFingerprintsAsync(seeded.HouseholdA, 1);
        var other = await recipes.ListFingerprintsAsync(seeded.HouseholdB, 100);

        await Assert.That(all.Select(f => f.Title)).IsEquivalentTo(["Dressing", "Older"]);
        var read = all.Single(f => f.Id == mine.Id);
        await Assert.That(read.SourceUrl).IsEqualTo(source);
        await Assert.That(read.Foods).IsEquivalentTo(["olive oil", "lemon"]);
        await Assert.That(all.Single(f => f.Id == older.Id).SourceUrl).IsNull();
        await Assert.That(newest.Select(f => f.Title)).IsEquivalentTo(["Dressing"]);
        await Assert.That(other.Select(f => f.Title)).IsEquivalentTo(["Theirs"]);
    }

    [Test]
    public async Task The_fingerprints_of_asked_recipes_are_the_households_own_with_no_limit_and_never_another_households()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var asked = CreateSampleRecipe("Asked");
        var left = CreateSampleRecipe("Left");
        var theirs = CreateSampleRecipe("Theirs");
        await recipes.AddAsync(seeded.HouseholdA, asked, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, left, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);

        var mine = await recipes.ListFingerprintsByRecipeIdsAsync(
            seeded.HouseholdA,
            [asked.Id, theirs.Id, Guid.NewGuid()]
        );
        var other = await recipes.ListFingerprintsByRecipeIdsAsync(seeded.HouseholdB, [asked.Id]);
        var none = await recipes.ListFingerprintsByRecipeIdsAsync(seeded.HouseholdA, []);

        await Assert.That(mine.Select(f => f.Title)).IsEquivalentTo(["Asked"]);
        await Assert.That(mine[0].Foods).IsEquivalentTo(["olive oil", "lemon"]);
        await Assert.That(other).IsEmpty();
        await Assert.That(none).IsEmpty();
    }

    [Test]
    public async Task The_ingredient_lines_of_only_the_asked_recipes_are_read_and_never_another_households()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var asked = CreateSampleRecipe("Asked");
        var other = CreateSampleRecipe("Other");
        var theirs = CreateSampleRecipe("Theirs");
        await recipes.AddAsync(seeded.HouseholdA, asked, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, other, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);

        var lines = await recipes.ListIngredientLinesByRecipeIdsAsync(
            seeded.HouseholdA,
            [asked.Id, theirs.Id]
        );
        var none = await recipes.ListIngredientLinesByRecipeIdsAsync(seeded.HouseholdA, []);

        await Assert.That(lines.Select(l => l.RecipeId).Distinct()).IsEquivalentTo([asked.Id]);
        await Assert
            .That(lines.Select(l => l.Text))
            .IsEquivalentTo(["1/3 cup olive oil", "1 1/2 tbsp lemon", "salt"]);
        await Assert.That(none).IsEmpty();
    }

    [Test]
    public async Task The_ingredient_lines_of_a_household_are_read_and_never_another_households()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var mine = CreateSampleRecipe("Mine");
        var theirs = CreateSampleRecipe("Theirs");
        await recipes.AddAsync(seeded.HouseholdA, mine, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);

        var lines = await recipes.ListIngredientLinesAsync(seeded.HouseholdA);

        await Assert.That(lines.Select(l => l.RecipeId).Distinct()).IsEquivalentTo([mine.Id]);
        await Assert.That(lines).Count().IsEqualTo(3);
    }

    private static Recipe CreateSampleRecipe(string title) =>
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
            new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero),
            1
        );
}
