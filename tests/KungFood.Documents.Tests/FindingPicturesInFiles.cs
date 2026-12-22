using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Documents.Tests;

public class FindingPicturesInFiles
{
    private static byte[] ReadPicture(string name) =>
        [0x89, 0x50, 0x4E, 0x47, .. System.Text.Encoding.ASCII.GetBytes(name)];

    [Test]
    public async Task A_scanned_pdf_offers_its_page_count()
    {
        var outcome = DocumentReaderHost.ReadPictures(
            DocumentFixtures.CreateScannedPdf(),
            ImportFileKind.Pdf
        );

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Pictures!.Pages).IsEqualTo(1);
        await Assert.That(outcome.Pictures.Images).IsEmpty();
    }

    [Test]
    public async Task The_pages_of_a_longer_pdf_are_counted()
    {
        var pdf = DocumentFixtures.CreatePdf(["one"], ["two"], ["three"]);

        var outcome = DocumentReaderHost.ReadPictures(pdf, ImportFileKind.Pdf);

        await Assert.That(outcome.Pictures!.Pages).IsEqualTo(3);
    }

    [Test]
    public async Task A_pdf_that_wants_a_password_is_password_protected()
    {
        var outcome = DocumentReaderHost.ReadPictures(
            DocumentFixtures.CreatePasswordProtectedPdf(),
            ImportFileKind.Pdf
        );

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.PasswordProtected);
    }

    [Test]
    public async Task A_damaged_pdf_is_unreadable_and_nothing_is_thrown()
    {
        var outcome = DocumentReaderHost.ReadPictures(
            DocumentFixtures.CreateCorruptPdf(),
            ImportFileKind.Pdf
        );

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task The_pictures_of_a_word_file_come_in_document_order_with_their_media_type_and_without_the_headers()
    {
        var docx = DocumentFixtures.CreateDocxOfPictures(
            ReadPicture("one"),
            ReadPicture("two"),
            ReadPicture("three")
        );

        var outcome = DocumentReaderHost.ReadPictures(docx, ImportFileKind.Docx);

        await Assert.That(outcome.IsFailed).IsFalse();
        var images = outcome.Pictures!.Images;
        await Assert
            .That(
                string.Join(
                    ",",
                    images.Select(i => System.Text.Encoding.ASCII.GetString(i.Content[4..]))
                )
            )
            .IsEqualTo("one,two,three");
        await Assert.That(images.Select(i => i.MediaType).Distinct()).IsEquivalentTo(["image/png"]);
        await Assert.That(outcome.Pictures.Pages).IsEqualTo(0);
    }

    [Test]
    public async Task A_word_file_with_no_pictures_has_nothing_to_read()
    {
        var outcome = DocumentReaderHost.ReadPictures(
            DocumentFixtures.CreateStewDocx(),
            ImportFileKind.Docx
        );

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NothingReadable);
    }

    [Test]
    public async Task Bytes_that_are_not_the_kind_asked_for_are_unreadable()
    {
        await Assert
            .That(
                DocumentReaderHost
                    .ReadPictures(DocumentFixtures.CreateStewDocx(), ImportFileKind.Pdf)
                    .Failure
            )
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(
                DocumentReaderHost
                    .ReadPictures(DocumentFixtures.CreatePlainZip(), ImportFileKind.Docx)
                    .Failure
            )
            .IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task A_zip_that_unpacks_to_too_much_is_too_long()
    {
        var outcome = DocumentReaderHost.ReadPictures(
            DocumentFixtures.CreateDocxBomb(120L * 1024 * 1024),
            ImportFileKind.Docx
        );

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
    }

    [Test]
    public async Task The_limits_are_on_pages_and_on_pictures_and_a_file_at_the_limit_passes()
    {
        await Assert.That(new DocumentPictures(10, []).OverLimit).IsNull();
        await Assert
            .That(new DocumentPictures(11, []).OverLimit)
            .IsEqualTo(ImportFailure.TooManyPages);
        var ten = Enumerable.Repeat(
            new KungFood.Domain.Models.ModelAttachment([1], "image/png"),
            10
        );
        await Assert.That(new DocumentPictures(0, [.. ten]).OverLimit).IsNull();
        await Assert
            .That(new DocumentPictures(0, [.. ten, .. ten.Take(1)]).OverLimit)
            .IsEqualTo(ImportFailure.TooManyImages);
    }
}
