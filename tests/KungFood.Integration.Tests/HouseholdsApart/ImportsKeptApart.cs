using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class ImportsKeptApart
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
        var import = CreateQueuedImport(seeded.AccountA);
        var snapshot = new ImportSnapshot(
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
        var import = CreateQueuedImport(seeded.AccountA);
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
            new ImportSnapshot(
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
        var import = CreateQueuedImport(seeded.AccountB);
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
    }

    [Test]
    public async Task A_draft_kept_with_its_photo_wanted_is_already_fetching_and_a_later_draft_leaves_that_state()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, CreatePageSnapshot("utf-8"));

        await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Pie", "Bake."),
            true
        );
        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        await imports.MarkImageFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportImageFailure.BlockedAddress
        );
        await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Tart", "Chill."),
            true
        );
        var readAgain = await imports.FindAsync(seeded.HouseholdA, import.Id);

        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(read.Image!.State).IsEqualTo(ImportImageState.Fetching);
        await Assert.That(readAgain!.Image!.State).IsEqualTo(ImportImageState.Failed);
    }

    [Test]
    public async Task A_draft_reads_back_exactly_and_a_later_draft_replaces_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(
            seeded.HouseholdA,
            import.Id,
            CreatePageSnapshot("windows-1252")
        );
        var draft = CreateImportDraft("Apple Pie", "Bake.");

        var drafted = await imports.MarkDraftedAsync(seeded.HouseholdA, import.Id, draft);
        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var replaced = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Tart", "Chill.")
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
        await Assert.That(back.Method).IsEqualTo(ExtractionSource.Microdata);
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
        var import = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, CreatePageSnapshot(null));
        await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Pie", "Bake.")
        );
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
        var import = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        var snapshot = CreatePageSnapshot(null);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, snapshot);
        await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Pie", "Bake.")
        );

        var failed = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.NothingReadable
        );
        var draftedAfter = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Late", "Late.")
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
        var queued = CreateQueuedImport(seeded.AccountA);
        var fetched = CreateQueuedImport(seeded.AccountB);
        await imports.AddAsync(seeded.HouseholdA, queued);
        await imports.AddAsync(seeded.HouseholdB, fetched);
        await imports.MarkFetchedAsync(seeded.HouseholdB, fetched.Id, CreatePageSnapshot(null));

        var draftedQueued = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            queued.Id,
            CreateImportDraft("Apple Pie", "Bake.")
        );
        var draftedByOther = await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            fetched.Id,
            CreateImportDraft("Apple Pie", "Bake.")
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
        var import = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);
        await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, CreatePageSnapshot(null));
        await imports.MarkDraftedAsync(
            seeded.HouseholdA,
            import.Id,
            CreateImportDraft("Apple Pie", "Bake.")
        );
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
            CreateImportDraft("Late", "Late.")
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
        var queued = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, queued);

        var saved = await imports.MarkSavedAsync(seeded.HouseholdA, queued.Id, Guid.NewGuid());

        await Assert.That(saved).IsFalse();
        await Assert
            .That((await imports.FindAsync(seeded.HouseholdA, queued.Id))!.Status)
            .IsEqualTo(ImportStatus.Queued);
    }

    [Test]
    public async Task A_chosen_recipe_keeps_its_parent_and_place_and_only_one_live_import_exists_for_a_place()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var parent = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, parent);
        await imports.MarkNeedsChoiceAsync(
            seeded.HouseholdA,
            parent.Id,
            CreatePageSnapshot(null),
            3
        );
        var child = CreateChildImport(seeded.AccountA, parent.Id, 2, "Pear Tart");

        await imports.AddAsync(seeded.HouseholdA, child);
        var twin = async () =>
            await imports.AddAsync(
                seeded.HouseholdA,
                CreateChildImport(seeded.AccountA, parent.Id, 2, "Pear Tart")
            );
        var read = await imports.FindAsync(seeded.HouseholdA, child.Id);
        var children = await imports.ListChildrenAsync(seeded.HouseholdA, parent.Id);
        await imports.MarkFailedAsync(seeded.HouseholdA, child.Id, ImportFailure.Unreadable);
        await imports.MarkDiscardedAsync(seeded.HouseholdA, child.Id);
        await imports.AddAsync(
            seeded.HouseholdA,
            CreateChildImport(seeded.AccountA, parent.Id, 2, "Pear Tart")
        );

        await Assert.That(read!.ParentId).IsEqualTo(parent.Id);
        await Assert.That(read.PartIndex).IsEqualTo(2);
        await Assert.That(read.PartTitle).IsEqualTo("Pear Tart");
        await Assert.That(children.Select(c => c.Id)).IsEquivalentTo([child.Id]);
        await Assert.That(twin).Throws<Exception>();
        await Assert
            .That((await imports.ListChildrenAsync(seeded.HouseholdA, parent.Id)).Count)
            .IsEqualTo(2);
    }

    [Test]
    public async Task The_queue_lists_unfinished_imports_newest_first_and_only_of_the_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var older = CreateQueuedImport(seeded.AccountA);
        var newer = CreateQueuedImport(seeded.AccountA) with { StartedAt = Started.AddMinutes(5) };
        var discarded = CreateQueuedImport(seeded.AccountA) with
        {
            StartedAt = Started.AddMinutes(6),
        };
        var other = CreateQueuedImport(seeded.AccountB);
        foreach (var import in new[] { older, newer, discarded })
            await imports.AddAsync(seeded.HouseholdA, import);
        await imports.AddAsync(seeded.HouseholdB, other);
        await imports.MarkFailedAsync(seeded.HouseholdA, discarded.Id, ImportFailure.TimedOut);
        await imports.MarkDiscardedAsync(seeded.HouseholdA, discarded.Id);

        var listed = await imports.ListOpenAsync(seeded.HouseholdA, 50);
        var capped = await imports.ListOpenAsync(seeded.HouseholdA, 1);

        await Assert.That(listed.Select(i => i.Id).SequenceEqual([newer.Id, older.Id])).IsTrue();
        await Assert.That(capped.Select(i => i.Id)).IsEquivalentTo([newer.Id]);
    }

    [Test]
    public async Task The_queue_counts_only_the_households_own_chosen_recipes_and_no_number_found_means_none_left_is_known()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var mine = CreateQueuedImport(seeded.AccountA);
        var theirs = CreateQueuedImport(seeded.AccountB);
        var old = CreateQueuedImport(seeded.AccountA) with { Status = ImportStatus.NeedsChoice };
        await imports.AddAsync(seeded.HouseholdA, mine);
        await imports.AddAsync(seeded.HouseholdB, theirs);
        await imports.AddAsync(seeded.HouseholdA, old);
        await imports.MarkNeedsChoiceAsync(seeded.HouseholdA, mine.Id, CreatePageSnapshot(null), 3);
        await imports.MarkNeedsChoiceAsync(
            seeded.HouseholdB,
            theirs.Id,
            CreatePageSnapshot(null),
            3
        );
        await imports.AddAsync(
            seeded.HouseholdA,
            CreateChildImport(seeded.AccountA, mine.Id, 0, "Soup")
        );
        foreach (var place in new[] { 0, 1 })
            await imports.AddAsync(
                seeded.HouseholdB,
                CreateChildImport(seeded.AccountB, theirs.Id, place, "Tart")
            );

        var listed = await imports.ListOpenAsync(seeded.HouseholdA, 50);

        var waiting = listed.Single(i => i.Id == mine.Id);
        await Assert.That((waiting.FoundCount, waiting.RecipesLeft)).IsEqualTo((3, 2));
        var unrecorded = listed.Single(i => i.Id == old.Id);
        await Assert.That(unrecorded.FoundCount).IsNull();
        await Assert.That(unrecorded.RecipesLeft).IsNull();
    }

    [Test]
    public async Task Discarding_drops_the_snapshot_and_draft_only_from_a_waiting_drafted_or_failed_import_of_the_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var waiting = CreateQueuedImport(seeded.AccountA);
        var queued = CreateQueuedImport(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, waiting);
        await imports.AddAsync(seeded.HouseholdA, queued);
        await imports.MarkNeedsChoiceAsync(
            seeded.HouseholdA,
            waiting.Id,
            CreatePageSnapshot(null),
            3
        );

        var byOther = await imports.MarkDiscardedAsync(seeded.HouseholdB, waiting.Id);
        var whileQueued = await imports.MarkDiscardedAsync(seeded.HouseholdA, queued.Id);
        var discarded = await imports.MarkDiscardedAsync(seeded.HouseholdA, waiting.Id);
        var twice = await imports.MarkDiscardedAsync(seeded.HouseholdA, waiting.Id);
        var failedAfter = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            waiting.Id,
            ImportFailure.TimedOut
        );

        var read = await imports.FindAsync(seeded.HouseholdA, waiting.Id);
        await Assert.That(byOther).IsFalse();
        await Assert.That(whileQueued).IsFalse();
        await Assert.That(discarded).IsTrue();
        await Assert.That(twice).IsFalse();
        await Assert.That(failedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Discarded);
        await Assert.That(read.Snapshot).IsNull();
    }

    private static Import CreateChildImport(Guid startedBy, Guid parent, int index, string title) =>
        CreateQueuedImport(startedBy) with
        {
            SourceUrl = null,
            Status = ImportStatus.Fetched,
            Kind = ImportSourceKind.Text,
            ParentId = parent,
            PartIndex = index,
            PartTitle = title,
            Snapshot = CreatePageSnapshot(null) with
            {
                FinalUrl = null,
                ContentType = "text/plain",
            },
        };

    private static ImportSnapshot CreatePageSnapshot(string? charset) =>
        new(
            new BlobId(Guid.NewGuid()),
            new Uri("https://recipes.example/pie"),
            Started.AddSeconds(3),
            new string('c', 64),
            "text/html",
            99,
            charset
        );

    private static ImportDraft CreateImportDraft(string title, string step) =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = title,
                Ingredients = ["1 1/3 cups flour, sifted", "2-3 apples", "1/3 cup sugar", "???"],
                StepSections = [new("Crust", [step])],
                Notes = ["Keeps."],
                PrepTime = TimeSpan.FromMinutes(15),
                Method = ExtractionSource.Microdata,
            }
        )!;

    private static Import CreateQueuedImport(Guid startedBy) =>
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
