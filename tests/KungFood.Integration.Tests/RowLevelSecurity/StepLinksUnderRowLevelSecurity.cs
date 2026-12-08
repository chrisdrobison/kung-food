using System.Text.Json.Nodes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class StepLinksUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Links_round_trip_in_order_through_add_replace_and_the_version_snapshots()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        var oil = recipe.IngredientGroups[0].Lines[0];
        var lemon = recipe.IngredientGroups[0].Lines[1];

        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var first = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);
        var step = recipe.StepGroups[0].Steps[0];
        var relinked = recipe with
        {
            Version = 2,
            UpdatedAt = Saved.AddMinutes(1),
            StepGroups =
            [
                recipe.StepGroups[0] with
                {
                    Steps = [step with { Links = [new IngredientLink(lemon.Id, 18, 5)] }],
                },
            ],
        };
        var replaced = await recipes.ReplaceAsync(seeded.HouseholdA, relinked, 1, seeded.AccountA);
        var second = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(first!.StepGroups[0].Steps[0]).IsEqualTo(step);
        await Assert
            .That(first.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo([
                new IngredientLink(oil.Id, 10, 3),
                new IngredientLink(lemon.Id, 18, 5),
            ]);
        await Assert.That(replaced).IsTrue();
        await Assert
            .That(second!.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo([new IngredientLink(lemon.Id, 18, 5)]);
        var v1 = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 1);
        var v2 = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 2);
        await Assert.That(v1!.StepGroups[0].Steps[0]).IsEqualTo(step);
        await Assert.That(v2!.StepGroups[0].Steps[0].Links).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Another_households_links_are_neither_read_nor_visible_to_a_filterless_query()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);

        var readByA = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(readByA).IsNull();
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    app,
                    "SELECT count(*) FROM \"StepIngredientLinks\" WHERE \"StepId\" = @id",
                    ("id", recipe.StepGroups[0].Steps[0].Id)
                )
            )
            .IsEqualTo(0L);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"StepIngredientLinks\" WHERE \"HouseholdId\" = @household",
                    ("household", seeded.HouseholdB)
                )
            )
            .IsEqualTo(2L);
    }

    [Test]
    public async Task Deleting_a_line_takes_its_links_but_leaves_the_step_and_its_text()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        var oil = recipe.IngredientGroups[0].Lines[0];
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "DELETE FROM \"RecipeIngredientLines\" WHERE \"Id\" = @id",
            ("id", oil.Id)
        );

        var read = await recipes.FindAsync(seeded.HouseholdA, recipe.Id);
        var step = read!.StepGroups[0].Steps[0];
        await Assert.That(step.Text).IsEqualTo(recipe.StepGroups[0].Steps[0].Text);
        await Assert
            .That(step.Links)
            .IsEquivalentTo([new IngredientLink(recipe.IngredientGroups[0].Lines[1].Id, 18, 5)]);
    }

    [Test]
    public async Task A_snapshot_saved_before_links_existed_reads_back_with_steps_that_have_no_links()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Dressing();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var snapshot = JsonNode.Parse(
            await Databases.Scalar<string>(
                admin,
                "SELECT \"Snapshot\"::text FROM \"RecipeVersions\" WHERE \"RecipeId\" = @id",
                ("id", recipe.Id)
            )
        )!;
        foreach (var group in snapshot["stepGroups"]!.AsArray())
        foreach (var step in group!["steps"]!.AsArray())
            step!.AsObject().Remove("links");
        await Databases.Run(
            admin,
            "UPDATE \"RecipeVersions\" SET \"Snapshot\" = @snapshot::jsonb WHERE \"RecipeId\" = @id",
            ("snapshot", snapshot.ToJsonString()),
            ("id", recipe.Id)
        );

        var old = await recipes.FindVersionAsync(seeded.HouseholdA, recipe.Id, 1);

        await Assert.That(snapshot.ToJsonString()).DoesNotContain("links");
        await Assert.That(old).IsNotNull();
        await Assert.That(old!.StepGroups[0].Steps[0].Text).IsEqualTo("Whisk the oil and lemon.");
        await Assert.That(old.StepGroups[0].Steps[0].Links).IsEmpty();
    }

    private static Recipe Dressing()
    {
        var oil = new IngredientLine(Guid.NewGuid(), "olive oil", null, "oil", null);
        var lemon = new IngredientLine(Guid.NewGuid(), "lemon", null, "lemon", null);
        return new Recipe(
            Guid.NewGuid(),
            "Dressing",
            [new IngredientGroup(Guid.NewGuid(), null, [oil, lemon])],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [
                        new Step(
                            Guid.NewGuid(),
                            "Whisk the oil and lemon.",
                            [new IngredientLink(oil.Id, 10, 3), new IngredientLink(lemon.Id, 18, 5)]
                        ),
                    ]
                ),
            ],
            Saved,
            Saved,
            1
        );
    }
}
