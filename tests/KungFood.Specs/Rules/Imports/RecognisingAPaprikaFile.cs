using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Rules.Imports;

public class RecognisingAPaprikaFile
{
    private static readonly byte[] Gz = PaprikaFixtures.Gzip("{}");

    [Test]
    public async Task A_zip_with_a_paprikarecipe_entry_is_a_paprika_file_whatever_the_entry_holds()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(("lentil soup.paprikarecipe", Gz));

        await Assert.That(ImportFileTypes.Detect(file)).IsEqualTo(ImportFileKind.Paprika);
    }

    [Test]
    public async Task The_entry_suffix_is_matched_in_any_case_and_inside_folders()
    {
        var file = PaprikaFixtures.CreateLibraryFromEntries(("Export/LENTIL.PaprikaRecipe", Gz));

        await Assert.That(ImportFileTypes.Detect(file)).IsEqualTo(ImportFileKind.Paprika);
    }

    [Test]
    public async Task A_zip_with_no_such_entry_is_not_a_paprika_file()
    {
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.CreatePlainZip())).IsNull();
        await Assert
            .That(
                ImportFileTypes.Detect(
                    PaprikaFixtures.CreateLibraryFromEntries(("recipes.json", Gz))
                )
            )
            .IsNull();
    }

    [Test]
    public async Task A_word_file_stays_a_word_file()
    {
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.CreateStewDocx()))
            .IsEqualTo(ImportFileKind.Docx);
    }

    [Test]
    public async Task Bytes_that_are_not_a_zip_are_not_a_paprika_file_whatever_they_are_called()
    {
        await Assert.That(ImportFileTypes.Detect("lentil.paprikarecipes"u8.ToArray())).IsNull();
        await Assert.That(ImportFileTypes.Detect(Gz)).IsNull();
    }

    [Test]
    public async Task A_gzip_of_one_recipes_json_is_a_paprika_file_whatever_it_is_called()
    {
        var lone = PaprikaFixtures.Gzip(
            PaprikaFixtures.SerializeToJson(PaprikaFixtures.CreateRecipeFields("Lentil Soup"))
        );

        await Assert.That(ImportFileTypes.Detect(lone)).IsEqualTo(ImportFileKind.Paprika);
    }

    [Test]
    public async Task A_gzip_that_is_not_one_recipe_is_not_a_paprika_file()
    {
        byte[][] files =
        [
            PaprikaFixtures.Gzip("plain text"),
            PaprikaFixtures.Gzip("[{\"name\":\"x\"}]"),
            PaprikaFixtures.Gzip("{\"name\":\"  \"}"),
            PaprikaFixtures.Gzip("{\"name\":3}"),
            PaprikaFixtures.Gzip(new string('[', PaprikaRules.JsonMaxDepth + 1)),
            [.. PaprikaFixtures.Gzip("{\"name\":\"Broken\"}").Take(12), 1, 2, 3, 4, 5],
            PaprikaFixtures.CreateBombEntry("bomb", 40L * 1024 * 1024).Content,
        ];

        foreach (var file in files)
            await Assert.That(ImportFileTypes.Detect(file)).IsNull();
    }

    [Test]
    public async Task A_zip_with_more_entries_than_the_cap_is_not_listed()
    {
        var entries = Enumerable
            .Range(0, PaprikaRules.ZipMaxEntries)
            .Select(i => ($"r{i}.paprikarecipe", Gz))
            .ToArray();
        var over = entries.Append(("one-too-many.paprikarecipe", Gz)).ToArray();

        await Assert
            .That(ImportFileTypes.Detect(PaprikaFixtures.CreateLibraryFromEntries(entries)))
            .IsEqualTo(ImportFileKind.Paprika);
        await Assert
            .That(ImportFileTypes.Detect(PaprikaFixtures.CreateLibraryFromEntries(over)))
            .IsNull();
    }

    [Test]
    public async Task A_paprika_file_has_its_own_content_type_and_extension()
    {
        await Assert
            .That(ImportFileTypes.FindKind(ImportFileTypes.GetContentType(ImportFileKind.Paprika)))
            .IsEqualTo(ImportFileKind.Paprika);
        await Assert
            .That(ImportFileTypes.CleanName("", ImportFileKind.Paprika))
            .IsEqualTo("recipe.paprikarecipes");
    }
}
