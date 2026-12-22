using System.Security.Cryptography;
using System.Text;
using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Documents.Tests;

public class ReadingPaprikaFiles
{
    private static readonly byte[] Photo = GeneratedPictures.CreatePng(32, 32);

    [Test]
    public async Task Gzipped_entries_are_read_in_the_files_order_with_their_fields_as_written()
    {
        var soup = PaprikaFixtures.CreateRecipeFields(
            "Lentil Soup",
            PaprikaFixtures.EncodePhotoData(Photo)
        );
        var tart = PaprikaFixtures.CreateRecipeFields("Pear Tart");

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(
            PaprikaFixtures.CreateLibrary(soup, tart)
        );

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Skipped).IsEmpty();
        await Assert
            .That(outcome.Recipes.Select(r => r.Name))
            .IsEquivalentTo(["Lentil Soup", "Pear Tart"], CollectionOrdering.Matching);
        var first = outcome.Recipes[0];
        await Assert
            .That(first.Ingredients)
            .IsEqualTo("2 cups red lentils\n1 tbsp olive oil\n1 onion, diced\nsalt");
        await Assert.That(first.Directions).StartsWith("Rinse the lentils.");
        await Assert.That(first.Notes).StartsWith("Keeps three days");
        await Assert.That(first.Description).IsEqualTo("A plain weeknight soup.");
        await Assert.That(first.Servings).IsEqualTo("4 servings");
        await Assert.That(first.PrepTime).IsEqualTo("10 min");
        await Assert.That(first.CookTime).IsEqualTo("1 hr 5 min");
        await Assert.That(first.TotalTime).IsEqualTo("1 hr 15 min");
        await Assert.That(first.Source).IsEqualTo("Aunt Mira");
        await Assert.That(first.SourceUrl).IsEqualTo("https://example.com/recipes/lentil-soup");
        await Assert
            .That(first.Categories)
            .IsEquivalentTo(["Soups", "Weeknight"], CollectionOrdering.Matching);
        await Assert.That(first.NutritionalInfo).IsEqualTo("210 kcal per serving");
        await Assert.That(first.Photo).IsEquivalentTo(Photo);
        await Assert.That(outcome.Recipes[1].Photo).IsNull();
    }

    [Test]
    public async Task A_lone_gzipped_recipe_is_read_like_an_entry_of_an_export()
    {
        var fields = PaprikaFixtures.CreateRecipeFields(
            "Lentil Soup",
            PaprikaFixtures.EncodePhotoData(Photo)
        );
        var lone = PaprikaFixtures.CreateZipEntry(fields).Content;

        var alone = DocumentReaderHost.ReadPaprikaRecipes(lone);
        var inLibrary = DocumentReaderHost.ReadPaprikaRecipes(
            PaprikaFixtures.CreateLibrary(fields)
        );

        await Assert.That(alone.IsFailed).IsFalse();
        await Assert.That(alone.Skipped).IsEmpty();
        await Assert
            .That(alone.Recipes.Single().ToBytes())
            .IsEquivalentTo(inLibrary.Recipes.Single().ToBytes());
        await Assert
            .That(
                DocumentReaderHost
                    .ReadPaprikaRecipes(lone, withPhotos: false)
                    .Recipes.Single()
                    .Photo
            )
            .IsNull();
    }

    [Test]
    public async Task A_lone_gzip_that_is_not_a_recipe_or_is_damaged_or_too_big_is_refused()
    {
        var damaged = PaprikaFixtures.Gzip("{\"name\":\"Broken\"}");
        damaged = [.. damaged.Take(12), .. new byte[] { 1, 2, 3, 4, 5 }];

        await Assert
            .That(
                DocumentReaderHost
                    .ReadPaprikaRecipes(PaprikaFixtures.Gzip("{\"servings\":\"4\"}"))
                    .Failure
            )
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(DocumentReaderHost.ReadPaprikaRecipes(damaged).Failure)
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(
                DocumentReaderHost
                    .ReadPaprikaRecipes(
                        PaprikaFixtures.CreateBombEntry("Bomb", 40L * 1024 * 1024).Content
                    )
                    .Failure
            )
            .IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task Plain_json_entries_are_read_too()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            (
                "Beet Salad.paprikarecipe",
                Encoding.UTF8.GetBytes(
                    PaprikaFixtures.SerializeToJson(
                        PaprikaFixtures.CreateRecipeFields("Beet Salad")
                    )
                )
            )
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Recipes.Select(r => r.Name)).IsEquivalentTo(["Beet Salad"]);
    }

    [Test]
    public async Task Photos_are_left_out_when_not_asked_for()
    {
        var file = PaprikaFixtures.CreateLibrary(
            PaprikaFixtures.CreateRecipeFields(
                "Lentil Soup",
                PaprikaFixtures.EncodePhotoData(Photo)
            )
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file, withPhotos: false);

        await Assert.That(outcome.Recipes.Single().Photo).IsNull();
    }

    [Test]
    public async Task An_entry_that_is_not_json_is_named_and_skipped_and_the_rest_are_read()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            PaprikaFixtures.CreateZipEntry(PaprikaFixtures.CreateRecipeFields("Lentil Soup")),
            ("notes.paprikarecipe", PaprikaFixtures.Gzip("this is not json")),
            ("[1,2].paprikarecipe", PaprikaFixtures.Gzip("[1,2]")),
            ("nameless.paprikarecipe", PaprikaFixtures.Gzip("{\"ingredients\":\"1 egg\"}")),
            ("blank.paprikarecipe", PaprikaFixtures.Gzip("{\"name\":\"  \"}")),
            PaprikaFixtures.CreateZipEntry(PaprikaFixtures.CreateRecipeFields("Pear Tart"))
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert
            .That(outcome.Recipes.Select(r => r.Name))
            .IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert
            .That(outcome.Skipped.Select(s => s.Name))
            .IsEquivalentTo(["notes", "[1,2]", "nameless", "blank"], CollectionOrdering.Matching);
        await Assert.That(outcome.Skipped[0].Reason).IsEqualTo("It is not JSON text.");
        await Assert.That(outcome.Skipped[1].Reason).Contains("not an object");
        await Assert.That(outcome.Skipped[2].Reason).Contains("no name");
    }

    [Test]
    public async Task A_damaged_gzip_entry_is_skipped_and_the_rest_are_read()
    {
        var damaged = PaprikaFixtures.Gzip("{\"name\":\"Broken\"}");
        damaged = [.. damaged.Take(12), .. new byte[] { 1, 2, 3, 4, 5 }];
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            ("Broken.paprikarecipe", damaged),
            PaprikaFixtures.CreateZipEntry(PaprikaFixtures.CreateRecipeFields("Beet Salad"))
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Recipes.Select(r => r.Name)).IsEquivalentTo(["Beet Salad"]);
        await Assert.That(outcome.Skipped.Single().Name).IsEqualTo("Broken");
        await Assert.That(outcome.Skipped.Single().Reason).IsEqualTo("It could not be unpacked.");
    }

    [Test]
    public async Task Missing_and_wrongly_typed_fields_are_absent_and_never_fail_the_recipe()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            ("Bare.paprikarecipe", PaprikaFixtures.Gzip("{\"name\":\"Bare\"}")),
            (
                "Odd.paprikarecipe",
                PaprikaFixtures.Gzip(
                    "{\"name\":\"Odd\",\"servings\":6,\"ingredients\":null,\"directions\":{\"a\":1},\"categories\":7,\"rating\":\"x\"}"
                )
            )
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        var bare = outcome.Recipes[0];
        await Assert.That(bare.Ingredients).IsNull();
        await Assert.That(bare.Categories).IsEmpty();
        await Assert.That(bare.Photo).IsNull();
        var odd = outcome.Recipes[1];
        await Assert.That(odd.Servings).IsEqualTo("6");
        await Assert.That(odd.Ingredients).IsNull();
        await Assert.That(odd.Directions).IsNull();
        await Assert.That(odd.Categories).IsEmpty();
    }

    [Test]
    public async Task A_photo_that_is_not_base64_is_left_out_and_the_recipe_is_kept()
    {
        var fields = PaprikaFixtures.CreateRecipeFields("Lentil Soup", "this is *not* base64!");

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(PaprikaFixtures.CreateLibrary(fields));

        await Assert.That(outcome.Recipes.Single().Name).IsEqualTo("Lentil Soup");
        await Assert.That(outcome.Recipes.Single().Photo).IsNull();
    }

    [Test]
    public async Task Bytes_that_are_not_a_picture_are_passed_on_for_the_image_pipeline_to_judge()
    {
        var text = Encoding.UTF8.GetBytes("not a jpeg at all");
        var fields = PaprikaFixtures.CreateRecipeFields(
            "Lentil Soup",
            PaprikaFixtures.EncodePhotoData(text)
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(PaprikaFixtures.CreateLibrary(fields));

        await Assert.That(outcome.Recipes.Single().Photo).IsEquivalentTo(text);
    }

    [Test]
    public async Task Unicode_names_a_byte_order_mark_and_windows_line_endings_are_read()
    {
        var fields = PaprikaFixtures.CreateRecipeFields("Crème brûlée 🍮 / 味噌汁");
        fields["ingredients"] = "1 egg\r\n2 cups cream\r\n";
        var json = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes(PaprikaFixtures.SerializeToJson(fields)))
            .ToArray();
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            ("Crème brûlée 🍮.paprikarecipe", PaprikaFixtures.Gzip(json))
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Recipes.Single().Name).IsEqualTo("Crème brûlée 🍮 / 味噌汁");
        await Assert
            .That(outcome.Recipes.Single().Ingredients)
            .IsEqualTo("1 egg\r\n2 cups cream\r\n");
    }

    [Test]
    public async Task Entries_that_are_not_recipes_by_name_and_folders_are_ignored()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            PaprikaFixtures.CreateZipEntry(PaprikaFixtures.CreateRecipeFields("Lentil Soup")),
            ("__MACOSX/._Lentil Soup.txt", [0, 1]),
            ("readme.txt", "hello"u8.ToArray())
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Recipes.Single().Name).IsEqualTo("Lentil Soup");
        await Assert.That(outcome.Skipped).IsEmpty();
    }

    [Test]
    public async Task Bytes_that_are_not_a_zip_or_a_zip_with_no_recipes_are_unreadable()
    {
        await Assert
            .That(DocumentReaderHost.ReadPaprikaRecipes("not a zip"u8.ToArray()).Failure)
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(DocumentReaderHost.ReadPaprikaRecipes(DocumentFixtures.CreatePlainZip()).Failure)
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(
                DocumentReaderHost
                    .ReadPaprikaRecipes(PaprikaFixtures.CreateLibrary().Take(10).ToArray())
                    .Failure
            )
            .IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task More_recipes_than_the_limit_refuse_the_file()
    {
        var gz = PaprikaFixtures.Gzip("{\"name\":\"x\"}");
        var at = Enumerable
            .Range(0, PaprikaRules.MaxRecipes)
            .Select(i => ($"r{i}.paprikarecipe", gz))
            .ToArray();
        var over = at.Append(("one-more.paprikarecipe", gz)).ToArray();

        var allowed = DocumentReaderHost.ReadPaprikaRecipes(
            PaprikaFixtures.CreateLibraryFromEntries(at)
        );
        var refused = DocumentReaderHost.ReadPaprikaRecipes(
            PaprikaFixtures.CreateLibraryFromEntries(over)
        );

        await Assert.That(allowed.Recipes.Count).IsEqualTo(PaprikaRules.MaxRecipes);
        await Assert.That(refused.Failure).IsEqualTo(ImportFailure.TooManyRecipes);
    }

    [Test]
    public async Task An_entry_that_unpacks_to_far_more_than_its_size_refuses_the_whole_file()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            PaprikaFixtures.CreateZipEntry(PaprikaFixtures.CreateRecipeFields("Lentil Soup")),
            PaprikaFixtures.CreateBombEntry("Bomb", 40L * 1024 * 1024)
        );

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
        await Assert.That(outcome.Recipes).IsEmpty();
    }

    [Test]
    public async Task An_entry_over_the_entry_limit_refuses_the_whole_file_even_when_it_does_not_compress()
    {
        var noise = RandomNumberGenerator.GetBytes((int)PaprikaRules.EntryMaxBytes + 1);
        var file = PaprikaFixtures.CreateLibraryFromEntries(("Noise.paprikarecipe", noise));

        var outcome = DocumentReaderHost.ReadPaprikaRecipes(file);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
    }
}
