using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RecipeRemovalKeptApart
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Removing_a_recipe_removes_its_groups_lines_steps_links_and_versions_and_nothing_of_another_recipe()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = CreateDressingRecipe();
        var kept = CreateDressingRecipe();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        await recipes.ReplaceAsync(
            seeded.HouseholdA,
            recipe with
            {
                Title = "Better dressing",
                Version = 2,
                UpdatedAt = Saved.AddMinutes(1),
            },
            1,
            seeded.AccountA
        );
        await recipes.AddAsync(seeded.HouseholdA, kept, seeded.AccountA);

        var removed = await recipes.RemoveAsync(seeded.HouseholdA, recipe.Id);
        var removedAgain = await recipes.RemoveAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(removed).IsTrue();
        await Assert.That(removedAgain).IsFalse();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdA, recipe.Id)).IsNull();
        await Assert.That(await recipes.ListSavesAsync(seeded.HouseholdA, recipe.Id)).IsEmpty();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdA, kept.Id)).IsNotNull();
        await Assert
            .That(await recipes.ListSavesAsync(seeded.HouseholdA, kept.Id))
            .Count()
            .IsEqualTo(1);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        foreach (
            var (table, column, id) in new (string, string, Guid)[]
            {
                ("Recipes", "Id", recipe.Id),
                ("RecipeVersions", "RecipeId", recipe.Id),
                ("RecipeIngredientGroups", "RecipeId", recipe.Id),
                ("RecipeStepGroups", "RecipeId", recipe.Id),
            }
        )
            await Assert
                .That(
                    await Databases.QueryScalarAsync<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"{column}\" = @id",
                        ("id", id)
                    )
                )
                .IsEqualTo(0L);
        foreach (
            var (table, column, id) in new (string, string, Guid)[]
            {
                ("RecipeIngredientLines", "Id", recipe.IngredientGroups[0].Lines[0].Id),
                ("RecipeSteps", "Id", recipe.StepGroups[0].Steps[0].Id),
                ("StepIngredientLinks", "StepId", recipe.StepGroups[0].Steps[0].Id),
            }
        )
            await Assert
                .That(
                    await Databases.QueryScalarAsync<long>(
                        admin,
                        $"SELECT count(*) FROM \"{table}\" WHERE \"{column}\" = @id",
                        ("id", id)
                    )
                )
                .IsEqualTo(0L);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"StepIngredientLinks\" WHERE \"StepId\" = @id",
                    ("id", kept.StepGroups[0].Steps[0].Id)
                )
            )
            .IsEqualTo(2L);
    }

    [Test]
    public async Task Another_household_cannot_remove_the_recipe_and_the_database_still_holds_all_of_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = CreateDressingRecipe();
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);

        var removedByA = await recipes.RemoveAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(removedByA).IsFalse();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdB, recipe.Id)).IsNotNull();
        await Assert
            .That(await recipes.ListSavesAsync(seeded.HouseholdB, recipe.Id))
            .Count()
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_saved_import_is_found_by_its_recipe_and_marked_once_as_having_had_it_deleted()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var drafted = await SaveDraftedImportAsync(imports, seeded.HouseholdA, seeded.AccountA);
        var recipeId = Guid.NewGuid();
        await imports.MarkSavedAsync(seeded.HouseholdA, drafted.Id, recipeId);
        var recipeDeletedAt = Saved.AddHours(1);
        var foundByOther = await imports.FindByRecipeAsync(seeded.HouseholdB, recipeId);
        var found = await imports.FindByRecipeAsync(seeded.HouseholdA, recipeId);

        var byOther = await imports.MarkRecipeDeletedAsync(
            seeded.HouseholdB,
            drafted.Id,
            seeded.AccountB,
            recipeDeletedAt
        );
        var marked = await imports.MarkRecipeDeletedAsync(
            seeded.HouseholdA,
            drafted.Id,
            seeded.AccountA,
            recipeDeletedAt
        );
        var again = await imports.MarkRecipeDeletedAsync(
            seeded.HouseholdA,
            drafted.Id,
            seeded.AccountA,
            recipeDeletedAt
        );
        var failedAfter = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            drafted.Id,
            ImportFailure.TimedOut
        );

        var read = await imports.FindAsync(seeded.HouseholdA, drafted.Id);
        await Assert.That(foundByOther).IsNull();
        await Assert.That(found!.Id).IsEqualTo(drafted.Id);
        await Assert.That(await imports.FindByRecipeAsync(seeded.HouseholdA, recipeId)).IsNull();
        await Assert.That(byOther).IsFalse();
        await Assert.That(marked).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert.That(failedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(read.RecipeDeletedBy).IsEqualTo(seeded.AccountA);
        await Assert
            .That(read.RecipeDeletedAt!.Value.ToUnixTimeSeconds())
            .IsEqualTo(recipeDeletedAt.ToUnixTimeSeconds());
        await Assert.That(read.SourceUrl).IsEqualTo(drafted.SourceUrl);
        await Assert.That(read.Snapshot).IsNull();
        await Assert.That(read.Draft).IsNull();
        await Assert.That(read.RecipeId).IsNull();
    }

    private static async Task<Import> SaveDraftedImportAsync(
        IImportRepository imports,
        Guid household,
        Guid account
    )
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/dressing"),
            ImportStatus.Queued,
            account,
            Saved,
            null,
            null
        );
        await imports.AddAsync(household, import);
        await imports.MarkFetchedAsync(
            household,
            import.Id,
            new ImportSnapshot(
                new Domain.Blobs.BlobId(Guid.NewGuid()),
                import.SourceUrl,
                Saved,
                new string('c', 64),
                "text/html",
                10
            )
        );
        await imports.MarkDraftedAsync(
            household,
            import.Id,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Dressing",
                    Ingredients = ["1 lemon"],
                    Method = ExtractionSource.JsonLd,
                }
            )!
        );
        return import;
    }

    private static Recipe CreateDressingRecipe()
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
