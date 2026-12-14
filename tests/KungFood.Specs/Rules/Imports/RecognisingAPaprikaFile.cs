using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Rules.Imports;

public class RecognisingAPaprikaFile
{
    private static readonly byte[] Gz = PaprikaFixtures.Gzip("{}");

    [Test]
    public async Task A_zip_with_a_paprikarecipe_entry_is_a_paprika_file_whatever_the_entry_holds()
    {
        var file = PaprikaFixtures.LibraryOf(("lentil soup.paprikarecipe", Gz));

        await Assert.That(ImportFileTypes.Detect(file)).IsEqualTo(ImportFileKind.Paprika);
    }

    [Test]
    public async Task The_entry_suffix_is_matched_in_any_case_and_inside_folders()
    {
        var file = PaprikaFixtures.LibraryOf(("Export/LENTIL.PaprikaRecipe", Gz));

        await Assert.That(ImportFileTypes.Detect(file)).IsEqualTo(ImportFileKind.Paprika);
    }

    [Test]
    public async Task A_zip_with_no_such_entry_is_not_a_paprika_file()
    {
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.PlainZip())).IsNull();
        await Assert
            .That(ImportFileTypes.Detect(PaprikaFixtures.LibraryOf(("recipes.json", Gz))))
            .IsNull();
    }

    [Test]
    public async Task A_word_file_stays_a_word_file()
    {
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.StewDocx()))
            .IsEqualTo(ImportFileKind.Docx);
    }

    [Test]
    public async Task Bytes_that_are_not_a_zip_are_not_a_paprika_file_whatever_they_are_called()
    {
        await Assert.That(ImportFileTypes.Detect("lentil.paprikarecipes"u8.ToArray())).IsNull();
        await Assert.That(ImportFileTypes.Detect(Gz)).IsNull();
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
            .That(ImportFileTypes.Detect(PaprikaFixtures.LibraryOf(entries)))
            .IsEqualTo(ImportFileKind.Paprika);
        await Assert.That(ImportFileTypes.Detect(PaprikaFixtures.LibraryOf(over))).IsNull();
    }

    [Test]
    public async Task A_paprika_file_has_its_own_content_type_and_extension()
    {
        await Assert
            .That(ImportFileTypes.KindOf(ImportFileTypes.ContentTypeOf(ImportFileKind.Paprika)))
            .IsEqualTo(ImportFileKind.Paprika);
        await Assert
            .That(ImportFileTypes.CleanName("", ImportFileKind.Paprika))
            .IsEqualTo("recipe.paprikarecipes");
    }
}
