using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class NamingAndRecognisingImportFiles
{
    [Test]
    public async Task A_pdf_is_recognised_by_its_first_bytes_and_a_docx_by_its_parts()
    {
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.StewPdf()))
            .IsEqualTo(ImportFileKind.Pdf);
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.StewDocx()))
            .IsEqualTo(ImportFileKind.Docx);
    }

    [Test]
    public async Task Nothing_else_is_recognised()
    {
        await Assert.That(ImportFileTypes.Detect([])).IsNull();
        await Assert.That(ImportFileTypes.Detect("hello"u8.ToArray())).IsNull();
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.PlainZip())).IsNull();
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.LegacyDoc())).IsNull();
        await Assert.That(ImportFileTypes.IsLegacyOffice(DocumentFixtures.LegacyDoc())).IsTrue();
        await Assert.That(ImportFileTypes.IsLegacyOffice(DocumentFixtures.StewPdf())).IsFalse();
    }

    [Test]
    public async Task A_zip_with_more_entries_than_a_word_file_has_is_not_recognised_or_listed()
    {
        await Assert
            .That(
                ImportFileTypes.Detect(
                    DocumentFixtures.DocxWithEntries(ImportFileTypes.DocxMaxEntries - 2)
                )
            )
            .IsEqualTo(ImportFileKind.Docx);
        await Assert
            .That(
                ImportFileTypes.Detect(
                    DocumentFixtures.DocxWithEntries(ImportFileTypes.DocxMaxEntries - 1)
                )
            )
            .IsNull();
    }

    [Test]
    [Arguments("stew.pdf", "stew.pdf")]
    [Arguments("  stew.pdf  ", "stew.pdf")]
    [Arguments("C:\\Users\\sam\\stew.pdf", "stew.pdf")]
    [Arguments("../../etc/stew.pdf", "stew.pdf")]
    [Arguments("my\tstew\n.pdf", "mystew.pdf")]
    [Arguments("", "recipe.pdf")]
    [Arguments(null, "recipe.pdf")]
    [Arguments("..", "recipe.pdf")]
    [Arguments("folder/", "recipe.pdf")]
    public async Task A_file_name_loses_its_folders_control_characters_and_padding(
        string? given,
        string kept
    ) => await Assert.That(ImportFileTypes.CleanName(given, ImportFileKind.Pdf)).IsEqualTo(kept);

    [Test]
    public async Task A_long_file_name_is_cut_to_the_limit_and_keeps_its_extension()
    {
        var kept = ImportFileTypes.CleanName(new string('a', 500) + ".docx", ImportFileKind.Docx);

        await Assert.That(kept.Length).IsEqualTo(ImportRules.FileNameMaxLength);
        await Assert.That(kept).EndsWith(".docx");
    }

    [Test]
    public async Task A_blank_name_takes_the_kinds_extension()
    {
        await Assert
            .That(ImportFileTypes.CleanName(" ", ImportFileKind.Docx))
            .IsEqualTo("recipe.docx");
    }
}
