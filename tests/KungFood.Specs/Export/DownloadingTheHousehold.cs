using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Export;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Specs.Recipes;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Export;

public class DownloadingTheHousehold
{
    private static readonly byte[] PhotoBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5];

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync(
        Action<IServiceCollection>? replace = null
    )
    {
        var system = await ImportsSystem.StartAsync(replace: replace);
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Recipe> Make(SpecSystem system, SignedUpAccount who, string title) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [new IngredientLineDraft("1/3 cup oil", 1, 3, "cup", "oil", null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Heat.")])]
                )
            )
        ).Value;

    private static async Task<Recipe> Retitle(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        string title
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new UpdateRecipe(who.Caller, recipe.Id, recipe.Version, title, [], [])
            )
        ).Value;

    private static async Task Photograph(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        RecipePhotoState state = RecipePhotoState.Ready,
        bool keepOriginal = true,
        params (int Edge, byte[] Bytes)[] variants
    )
    {
        var blobs = system.Fake<InMemoryBlobStore>();
        var household = who.Caller.HouseholdId;
        var original = keepOriginal
            ? await blobs.StoreAsync(household, new Blob(PhotoBytes, "image/jpeg"))
            : new BlobId(Guid.NewGuid());
        List<PhotoVariant> made = [];
        foreach (var (edge, bytes) in variants)
            made.Add(
                new PhotoVariant(
                    edge,
                    edge,
                    edge,
                    PhotoVariantFormat.WebP,
                    await blobs.StoreAsync(household, new Blob(bytes, "image/webp")),
                    bytes.Length
                )
            );
        await system
            .Fake<InMemoryRecipePhotoRepository>()
            .ReplaceAsync(
                household,
                new RecipePhoto(
                    Guid.NewGuid(),
                    recipe.Id,
                    original,
                    ImageFormat.Jpeg,
                    4000,
                    3000,
                    state,
                    who.AccountId,
                    new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero),
                    Variants: made
                )
            );
    }

    private static async Task<Cookbook> Collect(
        SpecSystem system,
        SignedUpAccount who,
        string name,
        params Recipe[] recipes
    )
    {
        var book = (
            await system.Send<Result<Cookbook>>(new CreateCookbook(who.Caller, name, null))
        ).Value;
        foreach (var recipe in recipes)
            await system.Send<Result>(new AddRecipeToCookbook(who.Caller, book.Id, recipe.Id));
        return book;
    }

    private static string Stem(Recipe recipe) =>
        $"{ExportNamesOf(recipe.Title)}-{recipe.Id.ToString("N")[..8]}";

    private static string ExportNamesOf(string title) =>
        string.Join(
            '-',
            title.ToLowerInvariant().Split([' ', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
        );

    private static async Task<Archived> Download(SpecSystem system, SignedUpAccount who)
    {
        Archived? read = null;
        await system.Send<Result>(
            new ExportHousehold(who.Caller, async (archive, _) =>
                read = await Archived.ReadAsync(archive)
            )
        );
        return read!;
    }

    [Test]
    public async Task A_household_with_three_recipes_a_photo_and_two_edits_downloads_every_file_and_a_manifest_that_counts_them()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await Make(system, sam, "Pie");
        pie = await Retitle(system, sam, pie, "Apple Pie");
        pie = await Retitle(system, sam, pie, "Apple Pie (deep dish)");
        var chili = await Make(system, sam, "Chili");
        var beans = await Make(system, sam, "Beans");
        await Photograph(system, sam, pie);
        await Photograph(system, sam, chili, RecipePhotoState.Processing);
        await Collect(system, sam, "Weeknights", chili, pie);
        await Collect(system, sam, "Holidays", pie);

        var archive = await Download(system, sam);

        await Assert.That(archive.FileName).IsEqualTo("kung-food-2026-12-07.zip");
        await Assert
            .That(archive.Paths)
            .IsEquivalentTo(
                [
                    "README.txt",
                    $"recipes/{Stem(pie)}.jsonld",
                    $"versions/{Stem(pie)}/1.json",
                    $"versions/{Stem(pie)}/2.json",
                    $"versions/{Stem(pie)}/3.json",
                    $"photos/{Stem(pie)}.jpg",
                    $"recipes/{Stem(beans)}.jsonld",
                    $"versions/{Stem(beans)}/1.json",
                    $"recipes/{Stem(chili)}.jsonld",
                    $"versions/{Stem(chili)}/1.json",
                    "cookbooks.json",
                    "manifest.json",
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(archive.Paths[^1]).IsEqualTo("manifest.json");

        var manifest = archive.Json("manifest.json");
        var counts = manifest.GetProperty("counts");
        await Assert.That(manifest.GetProperty("formatVersion").GetInt32()).IsEqualTo(1);
        await Assert
            .That(manifest.GetProperty("household").GetString())
            .IsEqualTo("Sam's household");
        await Assert
            .That(manifest.GetProperty("exportedAt").GetString())
            .StartsWith("2026-12-07T09:00:00");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(3);
        await Assert.That(counts.GetProperty("versions").GetInt32()).IsEqualTo(5);
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("photosSkipped").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("cookbooks").GetInt32()).IsEqualTo(2);
        await Assert.That(archive.Bytes($"photos/{Stem(pie)}.jpg")).IsEquivalentTo(PhotoBytes);
        await Assert
            .That(archive.Json($"recipes/{Stem(pie)}.jsonld").GetProperty("image").GetString())
            .IsEqualTo($"../photos/{Stem(pie)}.jpg");
        await Assert
            .That(
                archive.Json($"recipes/{Stem(chili)}.jsonld").TryGetProperty("image", out var image)
            )
            .IsFalse();
    }

    [Test]
    public async Task Every_kept_version_is_written_with_its_number_when_it_was_saved_who_saved_it_and_the_recipe_as_it_was()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await Make(system, sam, "Pie");
        pie = await Retitle(system, sam, pie, "Apple Pie");

        var archive = await Download(system, sam);

        var first = archive.Json($"versions/{Stem(pie)}/1.json");
        var second = archive.Json($"versions/{Stem(pie)}/2.json");
        await Assert.That(first.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert.That(first.GetProperty("savedBy").GetString()).IsEqualTo("Sam");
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
    public async Task A_recipe_in_two_cookbooks_is_listed_in_both_in_each_cookbooks_order()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await Make(system, sam, "Pie");
        var chili = await Make(system, sam, "Chili");
        var weeknights = await Collect(system, sam, "Weeknights", chili, pie);
        var holidays = await Collect(system, sam, "Holidays", pie);
        await system.Send<Result>(
            new SetCookbookOrder(sam.Caller, weeknights.Id, [pie.Id, chili.Id])
        );

        var archive = await Download(system, sam);

        var books = archive
            .Json("cookbooks.json")
            .GetProperty("cookbooks")
            .EnumerateArray()
            .ToList();
        await Assert
            .That(books.Select(b => b.GetProperty("name").GetString()!))
            .IsEquivalentTo(["Holidays", "Weeknights"], CollectionOrdering.Matching);
        await Assert
            .That(
                books[1]
                    .GetProperty("recipes")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("path").GetString()!)
            )
            .IsEquivalentTo(
                [$"recipes/{Stem(pie)}.jsonld", $"recipes/{Stem(chili)}.jsonld"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(
                books[0]
                    .GetProperty("recipes")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("title").GetString()!)
            )
            .IsEquivalentTo(["Pie"]);
        await Assert.That(holidays.Name).IsEqualTo("Holidays");
    }

    [Test]
    public async Task A_household_with_no_recipes_still_downloads_with_a_manifest_of_zeros()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var archive = await Download(system, sam);

        await Assert
            .That(archive.Paths)
            .IsEquivalentTo(["README.txt", "cookbooks.json", "manifest.json"]);
        var counts = archive.Json("manifest.json").GetProperty("counts");
        foreach (
            var name in new[] { "recipes", "versions", "photos", "photosSkipped", "cookbooks" }
        )
            await Assert.That(counts.GetProperty(name).GetInt32()).IsEqualTo(0);
        await Assert
            .That(archive.Json("cookbooks.json").GetProperty("cookbooks").GetArrayLength())
            .IsEqualTo(0);
    }

    [Test]
    public async Task An_archive_never_holds_another_households_recipes_photos_versions_or_cookbooks()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var mine = await Make(system, sam, "Pie");
        var theirs = await Make(system, alex, "Secret Stew");
        await Photograph(system, alex, theirs);
        await Collect(system, alex, "Alex only", theirs);

        var archive = await Download(system, sam);

        await Assert.That(archive.Paths.Where(p => p.Contains("secret"))).IsEmpty();
        await Assert.That(archive.Paths).Contains($"recipes/{Stem(mine)}.jsonld");
        await Assert.That(archive.Paths.Any(p => p.StartsWith("photos/"))).IsFalse();
        var counts = archive.Json("manifest.json").GetProperty("counts");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("cookbooks").GetInt32()).IsEqualTo(0);
        await Assert.That(archive.Text("cookbooks.json")).DoesNotContain("Alex only");
    }

    [Test]
    public async Task Two_recipes_with_one_title_and_the_same_first_digits_of_their_ids_get_different_names()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var repository = system.Fake<InMemoryRecipeRepository>();
        var first = ExportFixtures.HandwrittenToast() with
        {
            Id = new("0195aaaa-bbbb-7000-8000-000000000001"),
        };
        var second = ExportFixtures.HandwrittenToast() with
        {
            Id = new("0195aaaa-bbbb-7000-8000-000000000002"),
        };
        await repository.AddAsync(sam.Caller.HouseholdId, first, sam.AccountId);
        await repository.AddAsync(sam.Caller.HouseholdId, second, sam.AccountId);

        var archive = await Download(system, sam);

        var recipes = archive.Paths.Where(p => p.StartsWith("recipes/")).ToList();
        await Assert.That(recipes.Count).IsEqualTo(2);
        await Assert.That(recipes.Distinct().Count()).IsEqualTo(2);
        await Assert.That(archive.Paths.Distinct().Count()).IsEqualTo(archive.Paths.Count);
        await Assert
            .That(
                archive
                    .Json("manifest.json")
                    .GetProperty("counts")
                    .GetProperty("recipes")
                    .GetInt32()
            )
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_photo_whose_original_is_gone_is_written_from_its_largest_copy_and_one_that_failed_is_skipped()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await Make(system, sam, "Pie");
        var chili = await Make(system, sam, "Chili");
        byte[] small = [1, 1];
        byte[] large = [2, 2, 2];
        await Photograph(
            system,
            sam,
            pie,
            keepOriginal: false,
            variants: [(320, small), (1280, large)]
        );
        await Photograph(system, sam, chili, RecipePhotoState.Failed);

        var archive = await Download(system, sam);

        await Assert.That(archive.Bytes($"photos/{Stem(pie)}.webp")).IsEquivalentTo(large);
        await Assert.That(archive.Paths.Count(p => p.StartsWith("photos/"))).IsEqualTo(1);
        var counts = archive.Json("manifest.json").GetProperty("counts");
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("photosSkipped").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Nothing_is_read_until_an_entry_is_asked_for_and_a_photo_is_read_only_with_its_recipe()
    {
        var reads = new CountingBlobs();
        var (system, sam) = await StartAsync(services =>
            services.AddSingleton<IBlobStore>(sp =>
                reads.Over(sp.GetRequiredService<InMemoryBlobStore>())
            )
        );
        await using var _ = system;
        var apple = await Make(system, sam, "Apple Pie");
        var beans = await Make(system, sam, "Beans");
        await Photograph(system, sam, apple);
        await Photograph(system, sam, beans);

        var beforeReading = -1;
        var afterFirstRecipe = -1;
        await system.Send<Result>(new ExportHousehold(sam.Caller, async (archive, _) =>
            {
                beforeReading = reads.Reads;
                await using var entries = archive.Entries.GetAsyncEnumerator();
                await entries.MoveNextAsync();
                await entries.MoveNextAsync();
                afterFirstRecipe = reads.Reads;
                while (await entries.MoveNextAsync())
                    ;
            }));

        await Assert.That(beforeReading).IsEqualTo(0);
        await Assert.That(afterFirstRecipe).IsEqualTo(1);
        await Assert.That(reads.Reads).IsEqualTo(2);
    }

    [Test]
    public async Task A_cancelled_download_stops_reading()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Make(system, sam, "Pie");
        using var cancel = new CancellationTokenSource();
        var stopped = false;

        await system.Send<Result>(new ExportHousehold(sam.Caller, async (archive, _) =>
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
