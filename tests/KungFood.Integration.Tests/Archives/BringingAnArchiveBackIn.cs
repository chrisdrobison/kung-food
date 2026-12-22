using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Recipes;
using KungFood.Domain.Archives;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

public class BringingAnArchiveBackIn
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_households_archive_brought_into_an_empty_household_adds_every_recipe_and_photo_and_each_recipe_exports_as_before()
    {
        var sam = await SamsArchive.StartAsync(App);

        var restore = await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var summary = restore.Summary!;
        await Assert.That(summary.Added).IsEqualTo(2);
        await Assert.That(summary.AlreadyHere).IsEqualTo(0);
        await Assert.That(summary.PhotosAdded).IsEqualTo(1);
        await Assert.That(summary.Unreadable).IsEmpty();
        await Assert.That(restore.RecipesTotal).IsEqualTo(2);
        await Assert.That(restore.RecipesDone).IsEqualTo(2);

        await App.WaitUntilPhotosSettledAsync(sam.Lee);
        var again = await App.Download(sam.Lee);
        await Assert.That(again.Paths.Count(p => p.StartsWith("recipes/"))).IsEqualTo(2);
        await Assert.That(again.Paths.Count(p => p.StartsWith("photos/"))).IsEqualTo(1);
        foreach (var path in sam.Original.Paths.Where(p => p.StartsWith("recipes/")))
        {
            var before = sam.Original.ReadJson(path).GetProperty("name").GetString();
            var after = again.Paths.Single(p =>
                p.StartsWith("recipes/")
                && again.ReadJson(p).GetProperty("name").GetString() == before
            );
            await Assert
                .That(ComparableRecipeFile.StripRestoreChanges(again.ReadText(after)))
                .IsEqualTo(ComparableRecipeFile.StripRestoreChanges(sam.Original.ReadText(path)));
        }
        await Assert
            .That(again.ReadBytes(again.Paths.Single(p => p.StartsWith("photos/"))))
            .IsEquivalentTo(sam.Picture);
    }

    [Test]
    public async Task Every_recipe_gets_new_ids_and_starts_at_version_1_with_one_kept_version()
    {
        var sam = await SamsArchive.StartAsync(App);

        await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        var recipes = await App.ListRecipesAsync(sam.Lee);
        await Assert.That(recipes.Count).IsEqualTo(2);
        foreach (var listing in recipes)
        {
            var recipe = await App.Read(sam.Lee, listing.Id);
            await Assert.That(recipe.Version).IsEqualTo(1);
            await Assert.That(recipe.Id).IsNotEqualTo(sam.Pie.Id);
            await Assert.That(recipe.Id).IsNotEqualTo(sam.Toast.Id);
            await Assert
                .That(recipe.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id))
                .DoesNotContain(sam.Pie.IngredientGroups[0].Lines[0].Id);
            var versions = (
                await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                    new ListRecipeVersions(sam.Lee, recipe.Id)
                )
            ).Value;
            await Assert.That(versions.Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task An_imported_recipe_keeps_where_it_came_from_and_its_exact_quantities_ranges_and_step_links()
    {
        var sam = await SamsArchive.StartAsync(App);
        await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        var listing = (await App.ListRecipesAsync(sam.Lee)).Single(r =>
            r.Title.StartsWith("Grand")
        );
        var recipe = await App.Read(sam.Lee, listing.Id);

        var original = sam.Pie;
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
        var sam = await SamsArchive.StartAsync(App);

        await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        var listing = (await App.ListRecipesAsync(sam.Lee)).Single(r =>
            r.Title.StartsWith("Grand")
        );
        await App.WaitUntilPhotosSettledAsync(sam.Lee);
        var photo = (await App.Read(sam.Lee, listing.Id)).Photo;
        await Assert.That(photo!.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(photo.AddedBy).IsEqualTo(sam.Lee.AccountId);
        await Assert.That(photo.Variants).IsNotEmpty();
        await Assert.That(App.Images.GetScript(sam.Picture).Requests.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Bringing_the_same_archive_in_twice_adds_nothing_the_second_time()
    {
        var sam = await SamsArchive.StartAsync(App);
        await App.BringInArchiveAsync(sam.Lee, sam.Zip);
        await App.WaitUntilPhotosSettledAsync(sam.Lee);
        var before = await App.Download(sam.Lee);

        var second = await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        await Assert.That(second.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(second.Summary!.Added).IsEqualTo(0);
        await Assert.That(second.Summary.AlreadyHere).IsEqualTo(2);
        await Assert.That(second.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That((await App.ListRecipesAsync(sam.Lee)).Count).IsEqualTo(2);
        var after = await App.Download(sam.Lee);
        await Assert.That(after.Paths).IsEquivalentTo(before.Paths, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_with_the_same_title_but_other_content_is_added_beside_the_one_already_here()
    {
        var sam = await SamsArchive.StartAsync(App);
        await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Lee,
                "toast",
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("2 slices bread", 2, 1, null, "bread", null)]
                    ),
                ],
                [new StepGroupInput(null, [new("Toast it.")])]
            )
        );

        var restore = await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.AlreadyHere).IsEqualTo(0);
        await Assert.That((await App.ListRecipesAsync(sam.Lee)).Count).IsEqualTo(3);
    }

    [Test]
    public async Task One_unreadable_recipe_file_is_named_in_the_summary_and_the_rest_come_in()
    {
        var sam = await SamsArchive.StartAsync(App);
        var broken = sam.ZipWithChanges(
            added:
            [
                ("recipes/broken-0001.jsonld", ArchiveFiles.EncodeUtf8("{ not json")),
                (
                    "recipes/another-app-0002.jsonld",
                    ArchiveFiles.EncodeUtf8("""{"@type":"Recipe","name":"Other"}""")
                ),
            ]
        );

        var restore = await App.BringInArchiveAsync(sam.Lee, broken);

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
        var lee = await App.CreateHouseholdAsync();
        var newer = ExportFixtures
            .ReadExpectedFile("handwritten-toast.jsonld")
            .Replace("\"formatVersion\": 1", "\"formatVersion\": 2");

        var restore = await App.BringInArchiveAsync(
            lee,
            ArchiveFiles.Zip(
                ("manifest.json", ArchiveFiles.Manifest),
                ("recipes/toast-1.jsonld", ArchiveFiles.EncodeUtf8(newer))
            )
        );

        await Assert.That(restore.Summary!.Added).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().Reason).Contains("newer version");
    }

    [Test]
    public async Task Only_the_layout_of_ADR_0042_is_read_and_everything_else_is_ignored()
    {
        var sam = await SamsArchive.StartAsync(App);
        var extra = sam.ZipWithChanges(
            added:
            [
                ("notes/readme.md", ArchiveFiles.EncodeUtf8("hello")),
                ("recipes/sub/deeper.jsonld", ArchiveFiles.EncodeUtf8("{ not json")),
                ("recipes/notes.txt", ArchiveFiles.EncodeUtf8("not a recipe")),
                ("photos/sub/x.jpg", sam.Picture),
                ("recipes/", []),
            ]
        );

        var restore = await App.BringInArchiveAsync(sam.Lee, extra);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.Unreadable).IsEmpty();
    }

    [Test]
    public async Task A_recipe_whose_photo_is_missing_from_the_archive_is_added_without_it_and_says_so()
    {
        var sam = await SamsArchive.StartAsync(App);
        var noPhoto = sam.ZipWithChanges(without: p => p.StartsWith("photos/"));

        var restore = await App.BringInArchiveAsync(sam.Lee, noPhoto);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().Reason).Contains("photo");
    }

    [Test]
    public async Task A_file_that_is_not_a_photo_is_not_added_as_one_and_the_recipe_still_comes_in()
    {
        var sam = await SamsArchive.StartAsync(App);
        var notAPhoto = sam.ZipWithChanges(
            changing: (path, bytes) =>
                path.StartsWith("photos/") ? ArchiveFiles.EncodeUtf8("not a picture") : bytes
        );

        var restore = await App.BringInArchiveAsync(sam.Lee, notAPhoto);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.PhotosAdded).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable.Single().File).StartsWith("photos/");
    }

    [Test]
    public async Task The_upload_is_kept_while_it_waits_and_deleted_when_the_work_ends()
    {
        var lee = await App.CreateHouseholdAsync();
        var zip = ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            (
                "recipes/toast-1.jsonld",
                ArchiveFiles.EncodeUtf8(ExportFixtures.ReadExpectedFile("handwritten-toast.jsonld"))
            )
        );

        var started = await App.StartRestoreAsync(lee, zip);
        var done = await App.WaitUntilSettledAsync(lee, started.Value.Id);

        await Assert.That(started.Value.Status).IsEqualTo(ArchiveRestoreStatus.Queued);
        await Assert.That(started.Value.Blob).IsNotNull();
        await Assert.That(started.Value.FileName).IsEqualTo("kung-food-2026-12-07.zip");
        await Assert.That(done.Blob).IsNull();
        await Assert.That(done.FinishedAt).IsNotNull();
        await Eventually.MustHoldAsync(
            async () =>
                await App.Blobs.ReadAsync(lee.HouseholdId, started.Value.Blob!.Value) is null
                && App.Blobs.CountHeldBlobs(lee.HouseholdId) == 0,
            "the upload to be removed"
        );
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_read_the_restore()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        var zip = ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            (
                "recipes/toast-1.jsonld",
                ArchiveFiles.EncodeUtf8(ExportFixtures.ReadExpectedFile("handwritten-toast.jsonld"))
            )
        );

        var restore = await App.BringInArchiveAsync(lee, zip);

        await Assert.That(restore.Summary!.Added).IsEqualTo(1);
        await Assert.That(await App.ListRecipesAsync(sam)).IsEmpty();
        await Assert.That((await App.ListRecipesAsync(lee)).Count).IsEqualTo(1);
        var theirs = await App.Send<Result<ArchiveRestore>>(new GetArchiveRestore(sam, restore.Id));
        await Assert.That(theirs.IsFailed).IsTrue();
        await Assert.That(theirs.Errors[0]).IsTypeOf<NoSuchArchiveRestore>();
        var listed = await App.Send<IReadOnlyList<ArchiveRestore>>(new ListArchiveRestores(sam));
        await Assert.That(listed).IsEmpty();
        var mine = await App.Send<IReadOnlyList<ArchiveRestore>>(new ListArchiveRestores(lee));
        await Assert.That(mine.Select(r => r.Id)).IsEquivalentTo([restore.Id]);
    }

    [Test]
    public async Task Twelve_A_copy_still_names_the_household_it_was_copied_from()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Today);
        var copiedFrom = new CopiedFrom(
            "Casey Cook's household",
            Guid.NewGuid(),
            Guid.NewGuid(),
            3,
            Today.AddDays(-2)
        );
        await App.Keep(
            sam,
            ExportFixtures.CreateHandwrittenToast(ExportFixtures.CreateOwnIdGenerator()) with
            {
                CopiedFrom = copiedFrom,
            }
        );

        await App.BringInArchiveAsync(lee, ArchiveFiles.Zip(await App.Download(sam)));

        var brought = await App.Read(lee, (await App.ListRecipesAsync(lee)).Single().Id);
        await Assert.That(brought.CopiedFrom).IsEqualTo(copiedFrom);
    }

    [Test]
    [Arguments(
        """{"cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":2,"copiedAt":"2026-12-05T09:00:00Z"}"""
    )]
    [Arguments(
        """{"householdName":"","cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":2,"copiedAt":"2026-12-05T09:00:00Z"}"""
    )]
    [Arguments(
        """{"householdName":"Casey","cookbookId":"not an id","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":2,"copiedAt":"2026-12-05T09:00:00Z"}"""
    )]
    [Arguments(
        """{"householdName":"Casey","cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"00000000-0000-0000-0000-000000000000","version":2,"copiedAt":"2026-12-05T09:00:00Z"}"""
    )]
    [Arguments(
        """{"householdName":"Casey","cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":0,"copiedAt":"2026-12-05T09:00:00Z"}"""
    )]
    [Arguments(
        """{"householdName":"Casey","cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":2}"""
    )]
    [Arguments(
        """{"householdName":"Casey","cookbookId":"7d5f2b0e-6b53-4c63-9d3c-0a5a1b8f1c11","recipeId":"0c4f7d7e-2f6a-4b3e-8f43-5a7f0e3d9b22","version":2,"copiedAt":"yesterday"}"""
    )]
    public async Task A_recipe_file_with_a_copiedFrom_that_is_not_one_is_unreadable(
        string copiedFrom
    )
    {
        var lee = await App.CreateHouseholdAsync();
        var file = ExportFixtures
            .ReadExpectedFile("handwritten-toast.jsonld")
            .Replace("\"formatVersion\": 1", $"\"formatVersion\": 1, \"copiedFrom\": {copiedFrom}");

        var restore = await App.BringInArchiveAsync(
            lee,
            ArchiveFiles.Zip(
                ("manifest.json", ArchiveFiles.Manifest),
                ("recipes/toast-1.jsonld", ArchiveFiles.EncodeUtf8(file))
            )
        );

        await Assert.That(restore.Summary!.Added).IsEqualTo(0);
        await Assert.That(restore.Summary.Unreadable).Count().IsEqualTo(1);
    }
}
