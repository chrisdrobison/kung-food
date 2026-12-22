using FluentResults;
using KungFood.Application.Export;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Export;

public class DownloadingTheHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_household_with_three_recipes_a_photo_and_two_edits_downloads_every_file_and_a_manifest_that_counts_them()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Today);
        var pie = await App.Make(sam, "Pie");
        pie = await App.Retitle(sam, pie, "Apple Pie");
        pie = await App.Retitle(sam, pie, "Apple Pie (deep dish)");
        var chili = await App.Make(sam, "Chili");
        var beans = await App.Make(sam, "Beans");
        var picture = GeneratedPictures.CreatePng(400, 300);
        await App.Photograph(sam, pie, picture);
        var slow = GeneratedPictures.CreatePng(400, 300);
        App.Images.GetScript(slow).VariantTakes = TimeSpan.FromSeconds(1);
        var processing = new PhotoWorld(App, sam, chili);
        await processing.AddAsync(slow);

        var archive = await App.Download(sam);

        await Assert.That(archive.FileName).IsEqualTo("kung-food-2026-12-07.zip");
        await Assert
            .That(archive.Paths)
            .IsEquivalentTo(
                [
                    "README.txt",
                    $"recipes/{GetFileStem(pie)}.jsonld",
                    $"versions/{GetFileStem(pie)}/1.json",
                    $"versions/{GetFileStem(pie)}/2.json",
                    $"versions/{GetFileStem(pie)}/3.json",
                    $"photos/{GetFileStem(pie)}.png",
                    $"recipes/{GetFileStem(beans)}.jsonld",
                    $"versions/{GetFileStem(beans)}/1.json",
                    $"recipes/{GetFileStem(chili)}.jsonld",
                    $"versions/{GetFileStem(chili)}/1.json",
                    "cookbooks.json",
                    "manifest.json",
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(archive.Paths[^1]).IsEqualTo("manifest.json");

        var manifest = archive.ReadJson("manifest.json");
        var counts = manifest.GetProperty("counts");
        await Assert.That(manifest.GetProperty("formatVersion").GetInt32()).IsEqualTo(1);
        await Assert.That(manifest.GetProperty("household").GetString()).IsEqualTo("A");
        await Assert
            .That(manifest.GetProperty("exportedAt").GetString())
            .StartsWith("2026-12-07T09:00:00");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(3);
        await Assert.That(counts.GetProperty("versions").GetInt32()).IsEqualTo(5);
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("photosSkipped").GetInt32()).IsEqualTo(1);
        await Assert
            .That(archive.ReadBytes($"photos/{GetFileStem(pie)}.png"))
            .IsEquivalentTo(picture);
        await Assert
            .That(
                archive
                    .ReadJson($"recipes/{GetFileStem(pie)}.jsonld")
                    .GetProperty("image")
                    .GetString()
            )
            .IsEqualTo($"../photos/{GetFileStem(pie)}.png");
        await Assert
            .That(
                archive
                    .ReadJson($"recipes/{GetFileStem(chili)}.jsonld")
                    .TryGetProperty("image", out var image)
            )
            .IsFalse();
        await processing.WaitUntilSettledAsync();
    }

    [Test]
    public async Task Every_kept_version_is_written_with_its_number_when_it_was_saved_who_saved_it_and_the_recipe_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Today);
        var pie = await App.Make(sam, "Pie");
        pie = await App.Retitle(sam, pie, "Apple Pie");

        var archive = await App.Download(sam);

        var first = archive.ReadJson($"versions/{GetFileStem(pie)}/1.json");
        var second = archive.ReadJson($"versions/{GetFileStem(pie)}/2.json");
        await Assert.That(first.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert.That(first.GetProperty("savedBy").GetString()).IsEqualTo("A");
        await Assert
            .That(first.GetProperty("recipe").GetProperty("title").GetString())
            .IsEqualTo("Pie");
        await Assert
            .That(
                first
                    .GetProperty("recipe")
                    .GetProperty("ingredientGroups")[0]
                    .GetProperty("lines")[0]
                    .GetProperty("quantity")
                    .GetProperty("denominator")
                    .GetInt32()
            )
            .IsEqualTo(3);
        await Assert.That(second.GetProperty("version").GetInt32()).IsEqualTo(2);
        await Assert
            .That(second.GetProperty("recipe").GetProperty("title").GetString())
            .IsEqualTo("Apple Pie");
        await Assert.That(second.GetProperty("savedAt").GetString()).EndsWith("Z");
    }

    [Test]
    public async Task A_household_with_no_recipes_still_downloads_with_a_manifest_of_zeros()
    {
        var sam = await App.CreateHouseholdAsync();

        var archive = await App.Download(sam);

        await Assert
            .That(archive.Paths)
            .IsEquivalentTo(["README.txt", "cookbooks.json", "manifest.json"]);
        var counts = archive.ReadJson("manifest.json").GetProperty("counts");
        foreach (
            var name in new[] { "recipes", "versions", "photos", "photosSkipped", "cookbooks" }
        )
            await Assert.That(counts.GetProperty(name).GetInt32()).IsEqualTo(0);
        await Assert
            .That(archive.ReadJson("cookbooks.json").GetProperty("cookbooks").GetArrayLength())
            .IsEqualTo(0);
    }

    [Test]
    public async Task An_archive_never_holds_another_households_recipes_photos_or_versions()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var mine = await App.Make(sam, "Pie");
        var theirs = await App.Make(alex, "Secret Stew");
        await App.Photograph(alex, theirs);

        var archive = await App.Download(sam);

        await Assert.That(archive.Paths.Where(p => p.Contains("secret"))).IsEmpty();
        await Assert.That(archive.Paths).Contains($"recipes/{GetFileStem(mine)}.jsonld");
        await Assert.That(archive.Paths.Any(p => p.StartsWith("photos/"))).IsFalse();
        var counts = archive.ReadJson("manifest.json").GetProperty("counts");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Two_recipes_with_one_title_and_the_same_first_digits_of_their_ids_get_different_names()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = ExportFixtures.CreateHandwrittenToast(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            Id = new("0195aaaa-bbbb-7000-8000-000000000001"),
        };
        var second = ExportFixtures.CreateHandwrittenToast(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            Id = new("0195aaaa-bbbb-7000-8000-000000000002"),
        };
        await App.Keep(sam, first);
        await App.Keep(sam, second);

        var archive = await App.Download(sam);

        var recipes = archive.Paths.Where(p => p.StartsWith("recipes/")).ToList();
        await Assert.That(recipes.Count).IsEqualTo(2);
        await Assert.That(recipes.Distinct().Count()).IsEqualTo(2);
        await Assert.That(archive.Paths.Distinct().Count()).IsEqualTo(archive.Paths.Count);
        await Assert
            .That(
                archive
                    .ReadJson("manifest.json")
                    .GetProperty("counts")
                    .GetProperty("recipes")
                    .GetInt32()
            )
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_photo_whose_original_is_gone_is_written_from_its_largest_copy_and_one_that_failed_is_skipped()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.Make(sam, "Pie");
        var chili = await App.Make(sam, "Chili");
        var ready = await App.Photograph(sam, pie, GeneratedPictures.CreatePng(1400, 900));
        var broken = GeneratedPictures.CreatePng(400, 300);
        App.Images.GetScript(broken).VariantRefusal = ImageRefusal.Damaged;
        var failed = await App.Photograph(sam, chili, broken);
        await App.Blobs.RemoveAsync(sam.HouseholdId, ready.Original);
        var largest = ready
            .Variants.OrderByDescending(v => v.Edge)
            .ThenByDescending(v => v.Format == PhotoVariantFormat.WebP)
            .First();

        var archive = await App.Download(sam);

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(largest.Format).IsEqualTo(PhotoVariantFormat.WebP);
        var kept = await App.Blobs.ReadAsync(sam.HouseholdId, largest.Blob);
        await Assert
            .That(archive.ReadBytes($"photos/{GetFileStem(pie)}.webp"))
            .IsEquivalentTo(kept!.Content);
        await Assert.That(archive.Paths.Count(p => p.StartsWith("photos/"))).IsEqualTo(1);
        var counts = archive.ReadJson("manifest.json").GetProperty("counts");
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("photosSkipped").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Nothing_is_read_until_an_entry_is_asked_for_and_a_photo_is_read_only_with_its_recipe()
    {
        var sam = await App.CreateHouseholdAsync();
        var apple = await App.Make(sam, "Apple Pie");
        var beans = await App.Make(sam, "Beans");
        await App.Photograph(sam, apple);
        await App.Photograph(sam, beans);
        var before = App.Blobs.CountReads(sam.HouseholdId);

        var beforeReading = -1;
        var afterFirstRecipe = -1;
        await App.Send<Result>(new ExportHousehold(sam, async (archive, _) =>
            {
                beforeReading = App.Blobs.CountReads(sam.HouseholdId);
                await using var entries = archive.Entries.GetAsyncEnumerator();
                await entries.MoveNextAsync();
                await entries.MoveNextAsync();
                afterFirstRecipe = App.Blobs.CountReads(sam.HouseholdId);
                while (await entries.MoveNextAsync())
                    ;
            }));

        await Assert.That(beforeReading).IsEqualTo(before);
        await Assert.That(afterFirstRecipe).IsEqualTo(before + 1);
        await Assert.That(App.Blobs.CountReads(sam.HouseholdId)).IsEqualTo(before + 2);
    }

    [Test]
    public async Task A_cancelled_download_stops_reading()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Make(sam, "Pie");
        using var cancel = new CancellationTokenSource();
        var stopped = false;

        await App.Send<Result>(new ExportHousehold(sam, async (archive, _) =>
            {
                await using var entries = archive.Entries.GetAsyncEnumerator(cancel.Token);
                await entries.MoveNextAsync();
                await cancel.CancelAsync();
                try
                {
                    await entries.MoveNextAsync();
                }
                catch (OperationCanceledException)
                {
                    stopped = true;
                }
            }));

        await Assert.That(stopped).IsTrue();
    }
}
