using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Documents.Tests;

public class ReadingPdfs
{
    [Test]
    public async Task Each_printed_line_is_a_line_in_reading_order()
    {
        var outcome = Documents.Read(DocumentFixtures.StewPdf(), ImportFileKind.Pdf);

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert
            .That(outcome.Text!.Split('\n'))
            .IsEquivalentTo(DocumentFixtures.StewLines, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Pages_follow_one_another()
    {
        var pdf = DocumentFixtures.Pdf(["Page one line"], ["Page two line"]);

        var outcome = Documents.Read(pdf, ImportFileKind.Pdf);

        await Assert.That(outcome.Text).IsEqualTo("Page one line\nPage two line");
    }

    [Test]
    public async Task The_text_the_reader_makes_is_read_as_a_recipe_by_its_headings()
    {
        var outcome = Documents.Read(DocumentFixtures.StewPdf(), ImportFileKind.Pdf);

        var recipe = PastedTextReader.Read(outcome.Text!);

        await Assert.That(recipe!.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert.That(recipe.Ingredients.Count).IsEqualTo(2);
        await Assert.That(recipe.Unsplit).IsFalse();
    }

    [Test]
    public async Task A_pdf_with_no_letters_has_no_text_layer()
    {
        var outcome = Documents.Read(DocumentFixtures.ScannedPdf(), ImportFileKind.Pdf);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NoTextLayer);
    }

    [Test]
    public async Task A_damaged_pdf_is_unreadable_and_nothing_is_thrown()
    {
        var outcome = Documents.Read(DocumentFixtures.CorruptPdf(), ImportFileKind.Pdf);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task A_pdf_that_needs_a_password_is_refused_as_such()
    {
        var outcome = Documents.Read(DocumentFixtures.PasswordProtectedPdf(), ImportFileKind.Pdf);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.PasswordProtected);
    }

    [Test]
    public async Task More_than_fifty_pages_is_too_long_and_fifty_are_read()
    {
        var fifty = DocumentFixtures.Pdf([
            .. Enumerable.Range(1, 50).Select(n => new[] { $"Line {n}" }),
        ]);
        var fiftyOne = DocumentFixtures.Pdf([
            .. Enumerable.Range(1, 51).Select(n => new[] { $"Line {n}" }),
        ]);

        await Assert.That(Documents.Read(fifty, ImportFileKind.Pdf).IsFailed).IsFalse();
        await Assert
            .That(Documents.Read(fiftyOne, ImportFileKind.Pdf).Failure)
            .IsEqualTo(ImportFailure.TooLong);
    }

    [Test]
    public async Task More_text_than_the_limit_is_too_long_and_is_not_cut()
    {
        var line = new string('a', 90);
        var pages = Enumerable
            .Range(0, 49)
            .Select(_ => Enumerable.Range(0, 38).Select(_ => line).ToArray())
            .ToArray();
        var pdf = DocumentFixtures.Pdf(pages);

        var outcome = Documents.Read(pdf, ImportFileKind.Pdf);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
    }

    [Test]
    public async Task A_docx_given_as_a_pdf_is_unreadable()
    {
        var outcome = Documents.Read(DocumentFixtures.StewDocx(), ImportFileKind.Pdf);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task Recipes_on_separate_pages_with_no_blank_lines_between_them_are_found_one_by_one()
    {
        var pdf = DocumentFixtures.Pdf(
            ["Lentil Soup", "Ingredients", "1 cup lentils", "Method", "1. Simmer the lentils."],
            ["Pear Tart", "Ingredients", "3 pears", "1 sheet pastry", "Method", "1. Bake the tart."]
        );

        var outcome = Documents.Read(pdf, ImportFileKind.Pdf);
        var found = RecipeSplitter.FindSeveral(outcome.Text);

        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert.That(found.Select(f => f.IngredientLines)).IsEquivalentTo([1, 2]);
        await Assert.That(found[1].Text).DoesNotContain("lentils");
    }
}
