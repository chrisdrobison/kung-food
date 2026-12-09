using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.Models;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Imports;

public class ImportingSeveralRecipes
{
    private static readonly string[] Dishes =
    [
        "Lentil Soup",
        "Pear Tart",
        "Mushroom Risotto",
        "Beet Salad",
        "Oat Pancakes",
    ];

    private static string Recipe(string title) =>
        $"{title}\nIngredients\n2 cups {title.ToLowerInvariant()} base\n1 tbsp salt\n3 cloves garlic\n4 eggs\nMethod\n1. Mix everything together.\n2. Cook until done.";

    private static string Cookbook(int count) =>
        string.Join(
            "\n",
            Dishes
                .Concat(Enumerable.Range(6, 60).Select(n => $"Dish Number {n}"))
                .Take(count)
                .Select(Recipe)
        );

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync(
        Action<IServiceCollection>? replace = null
    )
    {
        var system = await ImportsSystem.StartAsync(replace: replace);
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Import> UploadedAsync(
        SpecSystem system,
        SignedUpAccount who,
        string name,
        string text
    )
    {
        system.Fake<FakeDocumentText>().Holds(name, text);
        var started = await system.Send<Result<Import>>(
            new StartFileImport(who.Caller, $"{name}.pdf", FakeDocumentText.Pdf(name))
        );
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
    }

    private static async Task<Import> PastedAsync(
        SpecSystem system,
        SignedUpAccount who,
        string text
    )
    {
        var started = await system.Send<Result<Import>>(new StartImport(who.Caller, null, text));
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
    }

    private static async Task<IReadOnlyList<Import>> ChosenAsync(
        SpecSystem system,
        SignedUpAccount who,
        Guid parent,
        params int[] indexes
    )
    {
        var chosen = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(who.Caller, parent, indexes)
        );
        await Assert.That(chosen.IsSuccess).IsTrue();
        return chosen.Value;
    }

    private static Task<Import> SettledAsync(
        SpecSystem system,
        SignedUpAccount who,
        Import import
    ) => ImportsSystem.SettledAsync(system, who.Caller, import.Id);

    private static async Task<Import> ReadAsync(SpecSystem system, SignedUpAccount who, Guid id) =>
        (await system.Send<Result<Import>>(new GetImport(who.Caller, id))).Value;

    private static async Task<IReadOnlyList<Import>> QueueAsync(
        SpecSystem system,
        SignedUpAccount who
    ) => await system.Send<IReadOnlyList<Import>>(new ListImports(who.Caller));

    private static CreateRecipe Reviewed(SignedUpAccount sam, Guid importId, string title) =>
        new(
            sam.Caller,
            title,
            [
                new IngredientGroupDraft(
                    null,
                    [new IngredientLineDraft("1 tbsp salt", 1, 1, "tbsp", "salt", null)]
                ),
            ],
            [new StepGroupDraft(null, [new("Mix everything together.")])],
            importId
        );

    [Test]
    public async Task A_file_with_several_recipes_waits_for_a_choice_and_lists_what_was_found()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await UploadedAsync(system, sam, "cookbook", Cookbook(3));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.NeedsChoice);
        await Assert.That(import.Draft).IsNull();
        var read = await ReadAsync(system, sam, import.Id);
        await Assert.That(read.Found!.Select(f => f.Title)).IsEquivalentTo(Dishes.Take(3));
        await Assert.That(read.Found![0].IngredientLines).IsEqualTo(4);
        await Assert.That(read.Found![0].Steps).IsEqualTo(2);
        await Assert
            .That(read.Found![0].Preview)
            .IsEquivalentTo(["2 cups lentil soup base", "1 tbsp salt", "3 cloves garlic"]);
        await Assert.That(read.Text).IsNull();
        await Assert.That(read.Children).IsEmpty();
        await Assert.That(system.Fake<FakeModelGateway>().Asked).IsEmpty();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_file_with_one_recipe_goes_straight_to_a_draft_as_before()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await UploadedAsync(system, sam, "single", Recipe("Lentil Soup"));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo("Lentil Soup");
        await Assert.That((await ReadAsync(system, sam, import.Id)).Found).IsNull();
    }

    [Test]
    public async Task Pasted_text_with_several_recipes_waits_for_a_choice_at_once()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(
            new StartImport(sam.Caller, null, Cookbook(2))
        );

        await Assert.That(started.Value.Status).IsEqualTo(ImportStatus.NeedsChoice);
        var read = await ReadAsync(system, sam, started.Value.Id);
        await Assert.That(read.Found!.Count).IsEqualTo(2);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task More_than_fifty_recipes_fail_the_import_with_a_reason_and_fifty_are_offered(
        bool pasted
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var offered = pasted
            ? await PastedAsync(system, sam, Cookbook(ImportRules.MaxFoundRecipes))
            : await UploadedAsync(system, sam, "fifty", Cookbook(ImportRules.MaxFoundRecipes));
        var refused = pasted
            ? await PastedAsync(system, sam, Cookbook(ImportRules.MaxFoundRecipes + 1))
            : await UploadedAsync(
                system,
                sam,
                "fifty-one",
                Cookbook(ImportRules.MaxFoundRecipes + 1)
            );

        await Assert.That(offered.Status).IsEqualTo(ImportStatus.NeedsChoice);
        await Assert.That(refused.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(refused.Failure).IsEqualTo(ImportFailure.TooManyRecipes);
        await Assert.That(refused.Snapshot).IsNotNull();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(2);
    }

    [Test]
    public async Task Choosing_makes_an_import_for_each_with_its_own_text_and_each_is_drafted()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(4));

        var chosen = await ChosenAsync(system, sam, parent.Id, 2, 0);

        await Assert.That(chosen.Select(c => c.PartIndex!.Value)).IsEquivalentTo([2, 0]);
        await Assert.That(chosen.All(c => c.ParentId == parent.Id)).IsTrue();
        await Assert.That(chosen.All(c => c.Kind == ImportSourceKind.File)).IsTrue();
        await Assert.That(chosen.All(c => c.FileName == "cookbook.pdf")).IsTrue();
        await Assert.That(chosen.Select(c => c.Id).Distinct().Count()).IsEqualTo(2);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(3);

        foreach (var child in chosen)
        {
            var settled = await SettledAsync(system, sam, child);
            var own = await system
                .Fake<InMemoryBlobStore>()
                .ReadAsync(sam.Caller.HouseholdId, settled.Snapshot!.Blob);
            await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
            await Assert.That(settled.Snapshot.ContentType).IsEqualTo("text/plain");
            await Assert.That(settled.Snapshot.Blob).IsNotEqualTo(parent.Snapshot!.Blob);
            await Assert
                .That(Encoding.UTF8.GetString(own!.Content))
                .IsEqualTo(Recipe(Dishes[child.PartIndex!.Value]));
            await Assert.That(settled.Draft!.Title).IsEqualTo(Dishes[child.PartIndex.Value]);
            await Assert.That(settled.Draft.Method).IsEqualTo(ExtractedMethod.DocumentText);
        }
        await Assert.That(system.Fake<FakeModelGateway>().Asked).IsEmpty();
        await Assert
            .That((await ReadAsync(system, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.NeedsChoice);
    }

    [Test]
    public async Task A_chosen_recipe_is_reviewed_and_saved_like_any_import_and_records_the_file()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var child = await SettledAsync(
            system,
            sam,
            (await ChosenAsync(system, sam, parent.Id, 1))[0]
        );

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, child.Id, "Pear Tart"));

        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.Kind).IsEqualTo(ImportSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("cookbook.pdf");
        await Assert.That(provenance.ImportId).IsEqualTo(child.Id);
        await Assert
            .That((await ReadAsync(system, sam, child.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);

        await system.Send<Result>(new DeleteRecipe(sam.Caller, saved.Value.Id));

        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Recipes_chosen_from_pasted_text_are_pasted_text_imports()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await PastedAsync(system, sam, Cookbook(2));

        var child = await SettledAsync(
            system,
            sam,
            (await ChosenAsync(system, sam, parent.Id, 0))[0]
        );
        var text = (await ReadAsync(system, sam, child.Id)).Text;
        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, child.Id, "Lentil Soup"));

        await Assert.That(child.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(child.FileName).IsNull();
        await Assert.That(child.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(text).IsEqualTo(Recipe("Lentil Soup"));
        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.Kind).IsEqualTo(ImportSourceKind.Text);
    }

    [Test]
    public async Task The_waiting_import_lists_the_recipes_chosen_so_far_and_more_can_be_chosen_later()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(4));
        await ChosenAsync(system, sam, parent.Id, 3);
        await ChosenAsync(system, sam, parent.Id, 1);

        var read = await ReadAsync(system, sam, parent.Id);

        await Assert.That(read.Children!.Select(c => c.PartIndex!.Value)).IsEquivalentTo([1, 3]);
        await Assert.That(read.Found!.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Choosing_a_recipe_again_answers_the_import_already_made_and_makes_no_second()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var first = await ChosenAsync(system, sam, parent.Id, 1);

        var again = await ChosenAsync(system, sam, parent.Id, 1, 2);

        await Assert.That(again[0].Id).IsEqualTo(first[0].Id);
        await Assert.That(again[1].PartIndex).IsEqualTo(2);
        await Assert.That((await ReadAsync(system, sam, parent.Id)).Children!.Count).IsEqualTo(2);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_recipe_whose_import_was_discarded_can_be_chosen_again_as_a_new_import()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var first = await SettledAsync(
            system,
            sam,
            (await ChosenAsync(system, sam, parent.Id, 0))[0]
        );
        await system.Send<Result>(new DiscardImport(sam.Caller, first.Id));

        var again = await ChosenAsync(system, sam, parent.Id, 0);

        await Assert.That(again[0].Id).IsNotEqualTo(first.Id);
        await Assert
            .That((await ReadAsync(system, sam, parent.Id)).Children!.Select(c => c.Id))
            .IsEquivalentTo([again[0].Id]);
    }

    [Test]
    public async Task A_choice_that_is_empty_repeats_an_index_or_names_one_not_found_is_refused_and_nothing_is_made()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var blobs = system.Fake<InMemoryBlobStore>().Count;

        foreach (var indexes in new[] { Array.Empty<int>(), [1, 1], [3], [-1], [0, 7] })
        {
            var refused = await system.Send<Result<IReadOnlyList<Import>>>(
                new ChooseRecipes(sam.Caller, parent.Id, indexes)
            );
            await Assert.That(refused.HasError<ImportChoiceInvalid>()).IsTrue();
        }

        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(blobs);
    }

    [Test]
    public async Task Choosing_from_an_import_that_is_not_waiting_or_is_unknown_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var single = await UploadedAsync(system, sam, "single", Recipe("Lentil Soup"));

        var notWaiting = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, single.Id, [0])
        );
        var unknown = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, Guid.NewGuid(), [0])
        );

        await Assert.That(notWaiting.HasError<ImportHasNoChoice>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task The_queue_lists_unfinished_imports_newest_first_and_leaves_out_finished_ones()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var clock = system.Fake<FakeClock>();
        var drafted = await PastedAsync(system, sam, Recipe("Lentil Soup"));
        clock.Advance(TimeSpan.FromMinutes(1));
        var saved = await PastedAsync(system, sam, Recipe("Pear Tart"));
        await system.Send<Result<Recipe>>(Reviewed(sam, saved.Id, "Pear Tart"));
        clock.Advance(TimeSpan.FromMinutes(1));
        var discarded = await PastedAsync(system, sam, Recipe("Beet Salad"));
        await system.Send<Result>(new DiscardImport(sam.Caller, discarded.Id));
        clock.Advance(TimeSpan.FromMinutes(1));
        system.Fake<FakeDocumentText>().Refuses("broken", ImportFailure.Unreadable);
        var failed = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "broken.pdf", FakeDocumentText.Pdf("broken"))
        );
        await ImportsSystem.SettledAsync(system, sam.Caller, failed.Value.Id);
        clock.Advance(TimeSpan.FromMinutes(1));
        var waiting = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        clock.Advance(TimeSpan.FromMinutes(1));
        var child = await SettledAsync(
            system,
            sam,
            (await ChosenAsync(system, sam, waiting.Id, 2))[0]
        );
        var deletedRecipe = await PastedAsync(system, sam, Recipe("Oat Pancakes"));
        var deleted = await system.Send<Result<Recipe>>(
            Reviewed(sam, deletedRecipe.Id, "Oat Pancakes")
        );
        await system.Send<Result>(new DeleteRecipe(sam.Caller, deleted.Value.Id));

        var queue = await QueueAsync(system, sam);

        await Assert
            .That(
                queue
                    .Select(i => i.Id)
                    .SequenceEqual([child.Id, waiting.Id, failed.Value.Id, drafted.Id])
            )
            .IsTrue();
        await Assert
            .That(
                queue
                    .Select(i => i.Status)
                    .SequenceEqual([
                        ImportStatus.Drafted,
                        ImportStatus.NeedsChoice,
                        ImportStatus.Failed,
                        ImportStatus.Drafted,
                    ])
            )
            .IsTrue();
        await Assert
            .That(
                queue
                    .Select(i => i.DisplayName)
                    .SequenceEqual([
                        "Mushroom Risotto",
                        "cookbook.pdf",
                        "broken.pdf",
                        "Lentil Soup",
                    ])
            )
            .IsTrue();
        await Assert.That(queue[0].ParentId).IsEqualTo(waiting.Id);
        await Assert.That(queue[1].ParentId).IsNull();
    }

    [Test]
    public async Task A_chosen_recipe_is_named_by_its_title_before_its_draft_exists_and_pasted_text_has_a_default_name()
    {
        var chosen = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Fetched,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            Kind: ImportSourceKind.File,
            FileName: "cookbook.pdf",
            PartTitle: "Pear Tart"
        );
        var pasted = chosen with
        {
            Kind = ImportSourceKind.Text,
            FileName = null,
            PartTitle = null,
        };
        var address = pasted with { SourceUrl = new Uri("https://recipes.example/pancakes") };

        await Assert.That(chosen.DisplayName).IsEqualTo("Pear Tart");
        await Assert.That((chosen with { PartTitle = null }).DisplayName).IsEqualTo("cookbook.pdf");
        await Assert.That(pasted.DisplayName).IsEqualTo("Pasted text");
        await Assert.That(address.DisplayName).IsEqualTo("https://recipes.example/pancakes");
    }

    [Test]
    public async Task Discarding_a_waiting_import_removes_its_file_and_it_leaves_the_queue_but_its_chosen_recipes_stay()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var child = await SettledAsync(
            system,
            sam,
            (await ChosenAsync(system, sam, parent.Id, 0))[0]
        );
        var blobs = system.Fake<InMemoryBlobStore>();
        await Assert.That(blobs.Count).IsEqualTo(2);

        var discarded = await system.Send<Result>(new DiscardImport(sam.Caller, parent.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await Assert.That(blobs.Count).IsEqualTo(1);
        var read = await ReadAsync(system, sam, parent.Id);
        await Assert.That(read.Status).IsEqualTo(ImportStatus.Discarded);
        await Assert.That(read.Snapshot).IsNull();
        await Assert
            .That((await QueueAsync(system, sam)).Select(i => i.Id))
            .IsEquivalentTo([child.Id]);
        await Assert
            .That((await ReadAsync(system, sam, child.Id)).Status)
            .IsEqualTo(ImportStatus.Drafted);
        var choose = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [1])
        );
        await Assert.That(choose.HasError<ImportHasNoChoice>()).IsTrue();
    }

    [Test]
    public async Task A_drafted_and_a_failed_import_can_be_discarded_and_their_stored_text_goes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var drafted = await PastedAsync(system, sam, Recipe("Lentil Soup"));
        system.Fake<FakeDocumentText>().Refuses("broken", ImportFailure.Unreadable);
        var broken = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "broken.pdf", FakeDocumentText.Pdf("broken"))
        );
        var failed = await ImportsSystem.SettledAsync(system, sam.Caller, broken.Value.Id);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(2);

        await system.Send<Result>(new DiscardImport(sam.Caller, drafted.Id));
        await system.Send<Result>(new DiscardImport(sam.Caller, failed.Id));

        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
        await Assert.That(await QueueAsync(system, sam)).IsEmpty();
    }

    [Test]
    public async Task A_saved_import_cannot_be_discarded_and_keeps_its_file()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await PastedAsync(system, sam, Recipe("Lentil Soup"));
        await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, "Lentil Soup"));

        var refused = await system.Send<Result>(new DiscardImport(sam.Caller, import.Id));

        await Assert.That(refused.HasError<ImportAlreadySaved>()).IsTrue();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        await Assert
            .That((await ReadAsync(system, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task An_import_discarded_twice_or_unknown_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await PastedAsync(system, sam, Recipe("Lentil Soup"));
        await system.Send<Result>(new DiscardImport(sam.Caller, import.Id));

        var twice = await system.Send<Result>(new DiscardImport(sam.Caller, import.Id));
        var unknown = await system.Send<Result>(new DiscardImport(sam.Caller, Guid.NewGuid()));

        await Assert.That(twice.HasError<ImportNotDiscardable>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task A_blob_store_that_fails_to_remove_the_file_does_not_stop_the_discard()
    {
        var (system, sam) = await StartAsync(services =>
            services.AddSingleton<IBlobStore>(sp => new RefusingBlobRemoval(
                sp.GetRequiredService<InMemoryBlobStore>()
            ))
        );
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(2));

        var discarded = await system.Send<Result>(new DiscardImport(sam.Caller, parent.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await Assert
            .That((await ReadAsync(system, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.Discarded);
        await Assert.That(await QueueAsync(system, sam)).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_see_choose_from_or_discard_the_import_nor_see_it_queued()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var parent = await UploadedAsync(system, sam, "cookbook", Cookbook(3));
        var child = (await ChosenAsync(system, sam, parent.Id, 0))[0];
        var blobs = system.Fake<InMemoryBlobStore>().Count;

        var reads = await system.Send<Result<Import>>(new GetImport(alex.Caller, parent.Id));
        var chooses = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(alex.Caller, parent.Id, [1])
        );
        var discards = await system.Send<Result>(new DiscardImport(alex.Caller, parent.Id));
        var discardsChild = await system.Send<Result>(new DiscardImport(alex.Caller, child.Id));

        await Assert.That(reads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(chooses.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(discards.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(discardsChild.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await QueueAsync(system, alex)).IsEmpty();
        await Assert.That((await QueueAsync(system, sam)).Count).IsEqualTo(2);
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(2);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(blobs);
        await Assert
            .That((await ReadAsync(system, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.NeedsChoice);
    }

    private const string CakeWithFrosting =
        "Carrot Cake\nIngredients\n2 cups flour\n3 carrots\n1 tsp cinnamon\nMethod\n1. Bake the cake.\nFrosting\nIngredients\n1 cup cream cheese\n2 cups icing sugar\nMethod\n1. Beat and spread.";

    [Test]
    public async Task Importing_it_all_as_one_recipe_makes_one_child_read_as_the_whole_text_always_was()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cake", CakeWithFrosting);
        await Assert.That(parent.Status).IsEqualTo(ImportStatus.NeedsChoice);

        var whole = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [], Whole: true)
        );
        var child = await SettledAsync(system, sam, whole.Value.Single());
        var plain = PastedTextReader.Read(CakeWithFrosting)!;

        await Assert.That(child.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(child.PartIndex).IsEqualTo(-1);
        await Assert.That(child.PartTitle).IsEqualTo("cake.pdf, as one recipe");
        await Assert.That(child.ParentId).IsEqualTo(parent.Id);
        await Assert.That(child.Draft!.Title).IsEqualTo(plain.Title);
        await Assert
            .That(child.Draft.IngredientGroups.Sum(g => g.Lines.Count))
            .IsEqualTo(plain.Ingredients.Count);
        await Assert
            .That((await ReadAsync(system, sam, child.Id)).Text)
            .IsEqualTo(CakeWithFrosting);
    }

    [Test]
    public async Task Importing_it_all_again_answers_the_same_child_and_can_sit_beside_recipes_chosen_by_place()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cake", CakeWithFrosting);
        var first = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [], Whole: true)
        );

        var again = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [], Whole: true)
        );
        var byPlace = await ChosenAsync(system, sam, parent.Id, 1);

        await Assert.That(again.Value.Single().Id).IsEqualTo(first.Value.Single().Id);
        await Assert.That(byPlace[0].PartIndex).IsEqualTo(1);
        var read = await ReadAsync(system, sam, parent.Id);
        await Assert.That(read.Children!.Count).IsEqualTo(2);
        await Assert.That(read.Children!.Select(c => c.PartIndex)).Contains(-1);
    }

    [Test]
    public async Task Importing_it_all_together_with_places_is_refused_and_nothing_is_made()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var parent = await UploadedAsync(system, sam, "cake", CakeWithFrosting);

        var both = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [0], Whole: true)
        );
        var neither = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam.Caller, parent.Id, [], Whole: false)
        );

        await Assert.That(both.HasError<ImportChoiceInvalid>()).IsTrue();
        await Assert.That(neither.HasError<ImportChoiceInvalid>()).IsTrue();
        await Assert.That((await ReadAsync(system, sam, parent.Id)).Children).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_import_the_document_as_one_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var parent = await UploadedAsync(system, sam, "cake", CakeWithFrosting);

        var refused = await system.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(alex.Caller, parent.Id, [], Whole: true)
        );

        await Assert.That(refused.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(1);
    }
}
