using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Rules.Imports;

public class NamingAndRecognisingImportFiles
{
    [Test]
    public async Task A_pdf_is_recognised_by_its_first_bytes_and_a_docx_by_its_parts()
    {
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.CreateStewPdf()))
            .IsEqualTo(ImportFileKind.Pdf);
        await Assert
            .That(ImportFileTypes.Detect(DocumentFixtures.CreateStewDocx()))
            .IsEqualTo(ImportFileKind.Docx);
    }

    [Test]
    public async Task Nothing_else_is_recognised()
    {
        await Assert.That(ImportFileTypes.Detect([])).IsNull();
        await Assert.That(ImportFileTypes.Detect("hello"u8.ToArray())).IsNull();
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.CreatePlainZip())).IsNull();
        await Assert.That(ImportFileTypes.Detect(DocumentFixtures.CreateLegacyDoc())).IsNull();
        await Assert
            .That(ImportFileTypes.IsLegacyOffice(DocumentFixtures.CreateLegacyDoc()))
            .IsTrue();
        await Assert
            .That(ImportFileTypes.IsLegacyOffice(DocumentFixtures.CreateStewPdf()))
            .IsFalse();
    }

    [Test]
    public async Task A_zip_with_more_entries_than_a_word_file_has_is_not_recognised_or_listed()
    {
        await Assert
            .That(
                ImportFileTypes.Detect(
                    DocumentFixtures.CreateDocxWithEntries(ImportFileTypes.DocxMaxEntries - 2)
                )
            )
            .IsEqualTo(ImportFileKind.Docx);
        await Assert
            .That(
                ImportFileTypes.Detect(
                    DocumentFixtures.CreateDocxWithEntries(ImportFileTypes.DocxMaxEntries - 1)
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

    [Test]
    [Arguments("photo-12mp.jpg", ImportFileKind.Jpeg)]
    [Arguments("orientation-6.jpg", ImportFileKind.Jpeg)]
    [Arguments("heic-landscape.heic", ImportFileKind.Heic)]
    [Arguments("heic-12mp.heic", ImportFileKind.Heic)]
    public async Task A_photo_is_recognised_by_its_content(string fixture, ImportFileKind kind)
    {
        await Assert.That(ImportFileTypes.Detect(ImageFixtures.Read(fixture))).IsEqualTo(kind);
    }

    [Test]
    public async Task A_png_is_recognised_and_other_pictures_are_not()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

        await Assert.That(ImportFileTypes.Detect(png)).IsEqualTo(ImportFileKind.Png);
        await Assert.That(ImportFileTypes.Detect("GIF89a\0\0"u8.ToArray())).IsNull();
        await Assert.That(ImportFileTypes.Detect("RIFF\0\0\0\0WEBPVP8 "u8.ToArray())).IsNull();
    }

    [Test]
    public async Task A_heif_with_a_heic_brand_is_a_heic_and_an_avif_is_not()
    {
        static byte[] BuildFtypHeader(string major, params string[] compatible) =>
            [
                0,
                0,
                0,
                (byte)(16 + (4 * compatible.Length)),
                .. "ftyp"u8.ToArray(),
                .. System.Text.Encoding.ASCII.GetBytes(major),
                0,
                0,
                0,
                0,
                .. compatible.SelectMany(brand => System.Text.Encoding.ASCII.GetBytes(brand)),
            ];

        await Assert
            .That(ImportFileTypes.Detect(BuildFtypHeader("heic")))
            .IsEqualTo(ImportFileKind.Heic);
        await Assert
            .That(ImportFileTypes.Detect(BuildFtypHeader("mif1", "miaf", "heic")))
            .IsEqualTo(ImportFileKind.Heic);
        await Assert.That(ImportFileTypes.Detect(BuildFtypHeader("avif", "mif1", "miaf"))).IsNull();
        await Assert.That(ImportFileTypes.Detect(BuildFtypHeader("mif1", "avif"))).IsNull();
        await Assert.That(ImportFileTypes.Detect(BuildFtypHeader("isom", "mp42"))).IsNull();
    }

    [Test]
    [Arguments(ImportFileKind.Jpeg, "recipe.jpg")]
    [Arguments(ImportFileKind.Png, "recipe.png")]
    [Arguments(ImportFileKind.Heic, "recipe.heic")]
    public async Task A_blank_name_takes_a_photos_extension_and_each_kind_has_its_content_type(
        ImportFileKind kind,
        string expected
    )
    {
        await Assert.That(ImportFileTypes.CleanName(null, kind)).IsEqualTo(expected);
        await Assert
            .That(ImportFileTypes.FindKind(ImportFileTypes.GetContentType(kind)))
            .IsEqualTo(kind);
        await Assert.That(kind.IsPicture()).IsTrue();
        await Assert.That(ImportFileKind.Pdf.IsPicture()).IsFalse();
    }
}
