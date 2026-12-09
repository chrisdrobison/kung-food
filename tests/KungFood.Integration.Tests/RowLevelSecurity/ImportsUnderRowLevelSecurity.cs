using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class ImportsUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Started = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_import_reads_back_queued_then_fetched_with_its_snapshot_facts()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            new Uri("https://www.recipes.example/pancakes"),
            Started.AddSeconds(3),
            new string('a', 64),
            "text/html",
            12_345
        );

        await imports.AddAsync(seeded.HouseholdA, import);
        var queued = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var marked = await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, snapshot);
        var fetched = await imports.FindAsync(seeded.HouseholdA, import.Id);

        await Assert.That(queued!.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(queued.SourceUrl).IsEqualTo(import.SourceUrl);
        await Assert.That(queued.StartedBy).IsEqualTo(seeded.AccountA);
        await Assert.That(queued.Snapshot).IsNull();
        await Assert.That(marked).IsTrue();
        await Assert.That(fetched!.Status).IsEqualTo(ImportStatus.Fetched);
        await Assert.That(fetched.Snapshot!.Blob).IsEqualTo(snapshot.Blob);
        await Assert.That(fetched.Snapshot.FinalUrl).IsEqualTo(snapshot.FinalUrl);
        await Assert
            .That(fetched.Snapshot.FetchedAt.ToUnixTimeSeconds())
            .IsEqualTo(snapshot.FetchedAt.ToUnixTimeSeconds());
        await Assert.That(fetched.Snapshot.Sha256).IsEqualTo(snapshot.Sha256);
        await Assert.That(fetched.Snapshot.ContentType).IsEqualTo("text/html");
        await Assert.That(fetched.Snapshot.Size).IsEqualTo(12_345);
    }

    [Test]
    public async Task A_failure_is_kept_with_its_reason_and_only_the_first_outcome_counts()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);

        var failed = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.NotAllowedByRobots
        );
        var failedAgain = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.TimedOut
        );
        var fetchedAfter = await imports.MarkFetchedAsync(
            seeded.HouseholdA,
            import.Id,
            new PageSnapshot(
                new BlobId(Guid.NewGuid()),
                import.SourceUrl,
                Started,
                new string('b', 64),
                "text/html",
                1
            )
        );

        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        await Assert.That(failed).IsTrue();
        await Assert.That(failedAgain).IsFalse();
        await Assert.That(fetchedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(read.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
        await Assert.That(read.Snapshot).IsNull();
    }

    [Test]
    public async Task Another_households_import_is_neither_read_nor_changed_and_a_filterless_query_sees_none()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountB);
        await imports.AddAsync(seeded.HouseholdB, import);

        var readByA = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var failedByA = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.BlockedAddress
        );
        var readByB = await imports.FindAsync(seeded.HouseholdB, import.Id);

        await Assert.That(readByA).IsNull();
        await Assert.That(failedByA).IsFalse();
        await Assert.That(readByB!.Status).IsEqualTo(ImportStatus.Queued);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    app,
                    "SELECT count(*) FROM \"Imports\" WHERE \"Id\" = @id",
                    ("id", import.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task A_write_into_another_household_is_refused_by_the_database()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(async () =>
                await Databases.Run(
                    app,
                    "INSERT INTO \"Imports\" (\"HouseholdId\", \"Id\", \"SourceUrl\", \"Status\", \"StartedBy\", \"StartedAt\") VALUES (@household, @id, 'https://x.example/', 'Queued', @account, now())",
                    ("household", seeded.HouseholdA),
                    ("id", Guid.NewGuid()),
                    ("account", seeded.AccountA)
                )
            )
            .Throws<Npgsql.PostgresException>();
    }

    [Test]
    public async Task A_draft_reads_back_exactly_and_a_later_draft_replaces_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, Snapshot("windows-1252"));
        var draft = Draft("Apple Pie", "Bake.");

        var drafted = await imports.MarkDraftedAsync(seeded.HouseholdA, import.Id, draft);
        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var replaced = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            Draft("Apple Tart", "Chill.")
        );
        var readAgain = await imports.FindAsync(seeded.HouseholdA, import.Id);

        await Assert.That(drafted).IsTrue();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(read.Snapshot!.Charset).IsEqualTo("windows-1252");
        var back = read.Draft!;
        await Assert.That(back.Title).IsEqualTo("Apple Pie");
        await Assert
            .That(back.IngredientGroups.Single().Lines)
            .IsEquivalentTo(draft.IngredientGroups.Single().Lines, CollectionOrdering.Matching);
        await Assert.That(back.IngredientGroups.Single().Lines[3].Unsure).IsTrue();
        await Assert
            .That(back.IngredientGroups.Single().Lines[1].Quantity!.Hi)
            .IsEqualTo(new Rational(3));
        await Assert
            .That(back.IngredientGroups.Single().Lines[0].Quantity!.Lo)
            .IsEqualTo(new Rational(4, 3));
        await Assert
            .That(back.StepGroups.Select(g => (g.Name, string.Join("|", g.Steps))))
            .IsEquivalentTo([((string?)"Crust", "Bake.")], CollectionOrdering.Matching);
        await Assert.That(back.Notes).IsEquivalentTo(["Keeps."], CollectionOrdering.Matching);
        await Assert.That(back.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(back.Completeness).IsEqualTo(draft.Completeness);
        await Assert.That(back.Method).IsEqualTo(ExtractedMethod.Microdata);
        await Assert.That(replaced).IsTrue();
        await Assert.That(readAgain!.Draft!.Title).IsEqualTo("Apple Tart");
    }

    [Test]
    public async Task A_stored_draft_with_members_added_or_missing_still_reads()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, Snapshot(null));
        await imports.MarkDraftedAsync(seeded.HouseholdA, import.Id, Draft("Apple Pie", "Bake."));
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "UPDATE \"Imports\" SET \"Draft\" = ('{\"title\":\"Old\",\"somethingNew\":[1,2],\"ingredientGroups\":[{\"name\":null,\"lines\":[{\"text\":\"2 eggs\",\"unsure\":false,\"later\":true}]}]}')::jsonb WHERE \"Id\" = @id",
            ("id", import.Id)
        );

        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);

        await Assert.That(read!.Draft!.Title).IsEqualTo("Old");
        await Assert
            .That(read.Draft.IngredientGroups.Single().Lines.Single().Text)
            .IsEqualTo("2 eggs");
        await Assert.That(read.Draft.StepGroups).IsEmpty();
        await Assert.That(read.Draft.Notes).IsEmpty();
    }

    [Test]
    public async Task A_page_that_gave_nothing_fails_the_import_keeps_its_snapshot_and_drops_any_draft()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        var snapshot = Snapshot(null);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, snapshot);
        await imports.MarkDraftedAsync(seeded.HouseholdA, import.Id, Draft("Apple Pie", "Bake."));

        var failed = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.NothingReadable
        );
        var draftedAfter = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            Draft("Late", "Late.")
        );

        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        await Assert.That(failed).IsTrue();
        await Assert.That(draftedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(read.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(read.Draft).IsNull();
        await Assert.That(read.Snapshot!.Blob).IsEqualTo(snapshot.Blob);
    }

    [Test]
    public async Task A_queued_import_takes_no_draft_and_another_household_cannot_draft_an_import()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var queued = Queued(seeded.AccountA);
        var fetched = Queued(seeded.AccountB);
        await imports.AddAsync(seeded.HouseholdA, queued);
        await imports.AddAsync(seeded.HouseholdB, fetched);
        await imports.MarkFetchedAsync(seeded.HouseholdB, fetched.Id, Snapshot(null));

        var draftedQueued = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            queued.Id,
            Draft("Apple Pie", "Bake.")
        );
        var draftedByOther = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            fetched.Id,
            Draft("Apple Pie", "Bake.")
        );

        await Assert.That(draftedQueued).IsFalse();
        await Assert.That(draftedByOther).IsFalse();
        var read = await imports.FindAsync(seeded.HouseholdB, fetched.Id);
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Fetched);
        await Assert.That(read.Draft).IsNull();
    }

    [Test]
    public async Task A_drafted_import_is_saved_once_as_a_recipe_and_nothing_changes_it_after()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, Snapshot(null));
        await imports.MarkDraftedAsync(seeded.HouseholdA, import.Id, Draft("Apple Pie", "Bake."));
        var recipeId = Guid.NewGuid();

        var savedByOther = await imports.MarkSavedAsync(seeded.HouseholdB, import.Id, recipeId);
        var saved = await imports.MarkSavedAsync(seeded.HouseholdA, import.Id, recipeId);
        var savedAgain = await imports.MarkSavedAsync(seeded.HouseholdA, import.Id, Guid.NewGuid());
        var failedAfter = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.NothingReadable
        );
        var draftedAfter = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            Draft("Late", "Late.")
        );

        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        await Assert.That(savedByOther).IsFalse();
        await Assert.That(saved).IsTrue();
        await Assert.That(savedAgain).IsFalse();
        await Assert.That(failedAfter).IsFalse();
        await Assert.That(draftedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(read.RecipeId).IsEqualTo(recipeId);
        await Assert.That(read.Draft!.Title).IsEqualTo("Apple Pie");
    }

    [Test]
    public async Task An_import_that_is_not_drafted_cannot_be_saved()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var queued = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, queued);

        var saved = await imports.MarkSavedAsync(seeded.HouseholdA, queued.Id, Guid.NewGuid());

        await Assert.That(saved).IsFalse();
        await Assert
            .That((await imports.FindAsync(seeded.HouseholdA, queued.Id))!.Status)
            .IsEqualTo(ImportStatus.Queued);
    }

    private static PageSnapshot Snapshot(string? charset) =>
        new(
            new BlobId(Guid.NewGuid()),
            new Uri("https://recipes.example/pie"),
            Started.AddSeconds(3),
            new string('c', 64),
            "text/html",
            99,
            charset
        );

    private static ImportDraft Draft(string title, string step) =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = title,
                Ingredients = ["1 1/3 cups flour, sifted", "2-3 apples", "1/3 cup sugar", "???"],
                StepSections = [new("Crust", [step])],
                Notes = ["Keeps."],
                PrepTime = TimeSpan.FromMinutes(15),
                Method = ExtractedMethod.Microdata,
            }
        )!;

    private static Import Queued(Guid startedBy) =>
        new(
            Guid.NewGuid(),
            new Uri("https://recipes.example/pancakes"),
            ImportStatus.Queued,
            startedBy,
            Started,
            null,
            null
        );
}
