using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Cookbooks;
using KungFood.Application.Export;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Export;
using KungFood.Specs.Imports;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Archives;

public class BringingAnArchiveBackIn
{
    private static async Task<(
        SpecSystem System,
        SignedUpAccount Lee,
        byte[] Zip,
        Archived Original
    )> HouseholdArchiveAsync()
    {
        var (system, sam, lee) = await BringingIn.StartAsync();
        var pie = ExportFixtures.ImportedApplePie();
        var toast = ExportFixtures.HandwrittenToast();
        await BringingIn.Keep(system, sam, pie);
        await BringingIn.Keep(system, sam, toast);
        await BringingIn.Photograph(system, sam, pie);
        await BringingIn.Collect(system, sam, "Weeknights", toast, pie);
        await BringingIn.Collect(system, sam, "Holidays", pie);
        var original = await BringingIn.Download(system, sam);
        return (system, lee, ArchiveFiles.Zip(original), original);
    }

    [Test]
    public async Task A_households_archive_brought_into_an_empty_household_adds_every_recipe_photo_and_cookbook_and_each_recipe_exports_as_before()
    {
        var (system, lee, zip, original) = await HouseholdArchiveAsync();
        await using var _ = system;

        var restore = await BringingIn.Run(system, lee, zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var summary = restore.Summary!;
        await Assert.That(summary.Added).IsEqualTo(2);
        await Assert.That(summary.AlreadyHere).IsEqualTo(0);
        await Assert.That(summary.PhotosAdded).IsEqualTo(1);
        await Assert.That(summary.Unreadable).IsEmpty();
        await Assert
            .That(summary.CookbooksMade)
            .IsEquivalentTo(["Holidays", "Weeknights"], CollectionOrdering.Matching);
        await Assert.That(restore.RecipesTotal).IsEqualTo(2);
        await Assert.That(restore.RecipesDone).IsEqualTo(2);

        await BringingIn.PhotosSettled(system, lee);
        var again = await BringingIn.Download(system, lee);
        await Assert.That(again.Paths.Count(p => p.StartsWith("recipes/"))).IsEqualTo(2);
        await Assert.That(again.Paths.Count(p => p.StartsWith("photos/"))).IsEqualTo(1);
        foreach (var path in original.Paths.Where(p => p.StartsWith("recipes/")))
        {
            var before = original.Json(path).GetProperty("name").GetString();
            var after = again.Paths.Single(p =>
                p.StartsWith("recipes/") && again.Json(p).GetProperty("name").GetString() == before
            );
            await Assert
                .That(ComparableRecipeFile.Of(again.Text(after)))
                .IsEqualTo(ComparableRecipeFile.Of(original.Text(path)));
        }
        await Assert
            .That(again.Bytes(again.Paths.Single(p => p.StartsWith("photos/"))))
            .IsEquivalentTo(BringingIn.PhotoBytes);
        var weeknights = again
            .Json("cookbooks.json")
            .GetProperty("cookbooks")
            .EnumerateArray()
            .Single(b => b.GetProperty("name").GetString() == "Weeknights");
        await Assert
            .That(
                weeknights
                    .GetProperty("recipes")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("title").GetString()!)
            )
            .IsEquivalentTo(["Toast", "Grand-mère's Apple Pie"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Every_recipe_gets_new_ids_and_starts_at_version_1_with_one_kept_version()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;

        await BringingIn.Run(system, lee, zip);

        var recipes = await BringingIn.RecipesOf(system, lee);
        await Assert.That(recipes.Count).IsEqualTo(2);
        foreach (var listing in recipes)
        {
            var recipe = (
                await system.Send<Result<Recipe>>(new GetRecipe(lee.Caller, listing.Id))
            ).Value;
            await Assert.That(recipe.Version).IsEqualTo(1);
            await Assert.That(recipe.Id).IsNotEqualTo(ExportFixtures.Id(1));
            await Assert.That(recipe.Id).IsNotEqualTo(ExportFixtures.Id(2));
            await Assert
                .That(recipe.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id))
                .DoesNotContain(ExportFixtures.Id(11));
            var versions = (
                await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                    new ListRecipeVersions(lee.Caller, recipe.Id)
                )
            ).Value;
            await Assert.That(versions.Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task An_imported_recipe_keeps_where_it_came_from_and_its_exact_quantities_ranges_and_step_links()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        await BringingIn.Run(system, lee, zip);

        var listing = (await BringingIn.RecipesOf(system, lee)).Single(r =>
            r.Title.StartsWith("Grand")
        );
        var recipe = (
            await system.Send<Result<Recipe>>(new GetRecipe(lee.Caller, listing.Id))
        ).Value;

        var original = ExportFixtures.ImportedApplePie();
        await Assert
            .That(recipe.Provenance!.SourceUrl)
            .IsEqualTo(new Uri("https://recipes.example/apple-pie"));
        await Assert.That(recipe.Provenance.Method).IsEqualTo(original.Provenance!.Method);
        await Assert.That(recipe.Provenance.ImportedAt).IsEqualTo(original.Provenance.ImportedAt);
        await Assert.That(recipe.Provenance.ImportId).IsNotEqualTo(original.Provenance.ImportId);
        await Assert
            .That(
                recipe
                    .IngredientGroups.SelectMany(g => g.Lines)
                    .Select(l => (l.Text, l.Quantity, l.Food, l.Note))
            )
            .IsEquivalentTo(
                original
                    .IngredientGroups.SelectMany(g => g.Lines)
                    .Select(l => (l.Text, l.Quantity, l.Food, l.Note)),
                CollectionOrdering.Matching
            );
        var filling = recipe.StepGroups[1].Steps[0];
        var sugar = recipe.IngredientGroups[1].Lines[0];
        await Assert.That(filling.Links.Select(l => l.LineId)).Contains(sugar.Id);
        await Assert.That(recipe.Yield).IsEqualTo(original.Yield);
        await Assert.That(recipe.TotalMinutes).IsEqualTo(120);
        await Assert.That(recipe.Notes).IsEquivalentTo(original.Notes, CollectionOrdering.Matching);
        await Assert.That(recipe.Tags).IsEquivalentTo(original.Tags, CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_photo_goes_through_the_photo_pipeline_and_becomes_ready()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;

        await BringingIn.Run(system, lee, zip);

        var listing = (await BringingIn.RecipesOf(system, lee)).Single(r =>
            r.Title.StartsWith("Grand")
        );
        var deadline = DateTime.UtcNow.AddSeconds(15);
        RecipePhoto? photo;
        do
        {
            photo = await system
                .Fake<InMemoryRecipePhotoRepository>()
                .FindAsync(lee.Caller.HouseholdId, listing.Id);
            await Task.Delay(20);
        } while (photo?.State != RecipePhotoState.Ready && DateTime.UtcNow < deadline);

        await Assert.That(photo!.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(photo.AddedBy).IsEqualTo(lee.AccountId);
        await Assert.That(photo.Variants).IsNotEmpty();
        await Assert.That(system.Fake<FakeImageProcessor>().Requests.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Bringing_the_same_archive_in_twice_adds_nothing_the_second_time()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        await BringingIn.Run(system, lee, zip);
        await BringingIn.PhotosSettled(system, lee);
        var before = await BringingIn.Download(system, lee);

        var second = await BringingIn.Run(system, lee, zip);

        await Assert.That(second.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(second.Summary!.Added).IsEqualTo(0);
        await Assert.That(second.Summary.AlreadyHere).IsEqualTo(2);
        await Assert.That(second.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That(second.Summary.CookbooksMade).IsEmpty();
        await Assert.That(second.Summary.CookbooksFilled).IsEmpty();
        await Assert.That((await BringingIn.RecipesOf(system, lee)).Count).IsEqualTo(2);
        var after = await BringingIn.Download(system, lee);
        await Assert.That(after.Paths).IsEquivalentTo(before.Paths, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_with_the_same_title_but_other_content_is_added_beside_the_one_already_here()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        await system.Send<Result<Recipe>>(
            new CreateRecipe(
                lee.Caller,
                "toast",
                [
                    new IngredientGroupDraft(
                        null,
                        [new IngredientLineDraft("2 slices bread", 2, 1, null, "bread", null)]
                    ),
                ],
                [new StepGroupDraft(null, [new("Toast it.")])]
            )
        );

        var restore = await BringingIn.Run(system, lee, zip);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.AlreadyHere).IsEqualTo(0);
        await Assert.That((await BringingIn.RecipesOf(system, lee)).Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_recipe_already_here_is_not_changed_and_still_joins_its_cookbook()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        var first = await BringingIn.Run(system, lee, zip);
        var listing = (await BringingIn.RecipesOf(system, lee)).Single(r => r.Title == "Toast");
        var weeknights = (
            await system.Send<IReadOnlyList<CookbookListing>>(new ListCookbooks(lee.Caller))
        ).Single(c => c.Name == "Weeknights");
        await system.Send<Result>(
            new RemoveRecipeFromCookbook(lee.Caller, weeknights.Id, listing.Id)
        );

        var second = await BringingIn.Run(system, lee, zip);

        await Assert.That(first.Summary!.Added).IsEqualTo(2);
        await Assert.That(second.Summary!.AlreadyHere).IsEqualTo(2);
        await Assert.That((await BringingIn.RecipesOf(system, lee)).Count).IsEqualTo(2);
        await Assert.That(second.Summary.CookbooksFilled).IsEquivalentTo(["Weeknights"]);
        var book = (
            await system.Send<Result<CookbookContents>>(new GetCookbook(lee.Caller, weeknights.Id))
        ).Value;
        await Assert
            .That(book.Recipes.Select(r => r.Title))
            .IsEquivalentTo(["Grand-mère's Apple Pie", "Toast"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cookbook_that_exists_gets_only_the_recipes_it_lacks_at_its_end()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        var mine = (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    lee.Caller,
                    "Lee's Chili",
                    [
                        new IngredientGroupDraft(
                            null,
                            [new IngredientLineDraft("beans", null, null, null, null, null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Simmer.")])]
                )
            )
        ).Value;
        var book = await BringingIn.Collect(system, lee, "WEEKNIGHTS", mine);

        var restore = await BringingIn.Run(system, lee, zip);

        await Assert.That(restore.Summary!.CookbooksMade).IsEquivalentTo(["Holidays"]);
        await Assert.That(restore.Summary.CookbooksFilled).IsEquivalentTo(["WEEKNIGHTS"]);
        var contents = (
            await system.Send<Result<CookbookContents>>(new GetCookbook(lee.Caller, book.Id))
        ).Value;
        await Assert
            .That(contents.Recipes.Select(r => r.Title))
            .IsEquivalentTo(
                ["Lee's Chili", "Toast", "Grand-mère's Apple Pie"],
                CollectionOrdering.Matching
            );
        await Assert.That(contents.Cookbook.Name).IsEqualTo("WEEKNIGHTS");
    }

    [Test]
    public async Task One_unreadable_recipe_file_is_named_in_the_summary_and_the_rest_come_in()
    {
        var (system, lee, _, original) = await HouseholdArchiveAsync();
        await using var _ = system;
        var broken = ArchiveFiles.Zip([
            .. original.Paths.Select(p => (p, original.Bytes(p))),
            ("recipes/broken-0001.jsonld", ArchiveFiles.Text("{ not json")),
            (
                "recipes/another-app-0002.jsonld",
                ArchiveFiles.Text("""{"@type":"Recipe","name":"Other"}""")
            ),
        ]);

        var restore = await BringingIn.Run(system, lee, broken);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert
            .That(restore.Summary.Unreadable.Select(u => u.File))
            .IsEquivalentTo(
                ["recipes/broken-0001.jsonld", "recipes/another-app-0002.jsonld"],
                CollectionOrdering.Matching
            );
        await Assert.That(restore.Summary.Unreadable.All(u => u.Reason.Length > 0)).IsTrue();
        await Assert.That(restore.RecipesTotal).IsEqualTo(4);
        await Assert.That(restore.RecipesDone).IsEqualTo(4);
    }

    [Test]
    public async Task A_recipe_file_made_by_a_newer_format_is_unreadable_with_that_reason()
    {
        var (system, sam, lee) = await BringingIn.StartAsync();
        await using var _ = system;
        var newer = ExportFixtures
            .Expected("handwritten-toast.jsonld")
            .Replace("\"formatVersion\": 1", "\"formatVersion\": 2");

        var restore = await BringingIn.Run(
            system,
            sam,
            ArchiveFiles.Zip(
                ("manifest.json", ArchiveFiles.Manifest),
                ("recipes/toast-1.jsonld", ArchiveFiles.Text(newer))
            )
        );

        await Assert.That(restore.Summary!.Added).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().Reason).Contains("newer version");
    }

    [Test]
    public async Task Only_the_layout_of_ADR_0042_is_read_and_everything_else_is_ignored()
    {
        var (system, lee, _, original) = await HouseholdArchiveAsync();
        await using var _ = system;
        var extra = ArchiveFiles.Zip([
            .. original.Paths.Select(p => (p, original.Bytes(p))),
            ("notes/readme.md", ArchiveFiles.Text("hello")),
            ("recipes/sub/deeper.jsonld", ArchiveFiles.Text("{ not json")),
            ("recipes/notes.txt", ArchiveFiles.Text("not a recipe")),
            ("photos/sub/x.jpg", BringingIn.PhotoBytes),
            ("recipes/", []),
        ]);

        var restore = await BringingIn.Run(system, lee, extra);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.Unreadable).IsEmpty();
    }

    [Test]
    public async Task A_recipe_whose_photo_is_missing_from_the_archive_is_added_without_it_and_says_so()
    {
        var (system, lee, _, original) = await HouseholdArchiveAsync();
        await using var _ = system;
        var noPhoto = ArchiveFiles.Zip([
            .. original
                .Paths.Where(p => !p.StartsWith("photos/"))
                .Select(p => (p, original.Bytes(p))),
        ]);

        var restore = await BringingIn.Run(system, lee, noPhoto);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().Reason).Contains("photo");
    }

    [Test]
    public async Task A_file_that_is_not_a_photo_is_not_added_as_one_and_the_recipe_still_comes_in()
    {
        var (system, lee, _, original) = await HouseholdArchiveAsync();
        await using var _ = system;
        system.Fake<FakeImageProcessor>().Facts = null;

        var restore = await BringingIn.Run(system, lee, ArchiveFiles.Zip(original));

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().File).StartsWith("photos/");
    }

    [Test]
    public async Task The_upload_is_kept_while_it_waits_and_deleted_when_the_work_ends()
    {
        var (system, lee, zip, _) = await HouseholdArchiveAsync();
        await using var _ = system;
        var blobs = system.Fake<InMemoryBlobStore>();
        var before = blobs.Count;

        var started = await BringingIn.Start(system, lee, zip);
        var done = await BringingIn.Settled(system, lee, started.Value.Id);

        await Assert.That(started.Value.Status).IsEqualTo(ArchiveRestoreStatus.Queued);
        await Assert.That(started.Value.Blob).IsNotNull();
        await Assert.That(started.Value.FileName).IsEqualTo("kung-food-2026-12-07.zip");
        await Assert.That(done.Blob).IsNull();
        await Assert.That(done.FinishedAt).IsNotNull();
        // The restored photo's own blobs are added; the upload is not among them.
        await Assert
            .That(await blobs.ReadAsync(lee.Caller.HouseholdId, started.Value.Blob!.Value))
            .IsNull();
        await Assert.That(blobs.Count).IsGreaterThanOrEqualTo(before);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_read_the_restore()
    {
        var (system, sam, lee) = await BringingIn.StartAsync();
        await using var _ = system;
        var zip = ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            (
                "recipes/toast-1.jsonld",
                ArchiveFiles.Text(ExportFixtures.Expected("handwritten-toast.jsonld"))
            )
        );

        var restore = await BringingIn.Run(system, lee, zip);

        await Assert.That(restore.Summary!.Added).IsEqualTo(1);
        await Assert.That(await BringingIn.RecipesOf(system, sam)).IsEmpty();
        await Assert.That((await BringingIn.RecipesOf(system, lee)).Count).IsEqualTo(1);
        var theirs = await system.Send<Result<ArchiveRestore>>(
            new GetArchiveRestore(sam.Caller, restore.Id)
        );
        await Assert.That(theirs.IsFailed).IsTrue();
        await Assert.That(theirs.Errors[0]).IsTypeOf<NoSuchArchiveRestore>();
        var listed = await system.Send<IReadOnlyList<ArchiveRestore>>(
            new ListArchiveRestores(sam.Caller)
        );
        await Assert.That(listed).IsEmpty();
        var mine = await system.Send<IReadOnlyList<ArchiveRestore>>(
            new ListArchiveRestores(lee.Caller)
        );
        await Assert.That(mine.Select(r => r.Id)).IsEquivalentTo([restore.Id]);
    }
}
