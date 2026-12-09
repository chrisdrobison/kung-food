using DocumentFormat.OpenXml.Wordprocessing;
using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Documents.Tests;

public class ReadingWordFiles
{
    [Test]
    public async Task Headings_list_items_and_paragraphs_are_lines_and_a_table_is_a_line_a_row_with_tabs_between_cells()
    {
        var outcome = Documents.Read(DocumentFixtures.StewDocx(), ImportFileKind.Docx);

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert
            .That(outcome.Text!.Split('\n'))
            .IsEquivalentTo(
                [
                    "Smoky Lentil Stew",
                    "Ingredients",
                    "1 1/2 cups brown lentils, rinsed",
                    "2 tbsp olive oil",
                    "Method",
                    "Heat the oil in a pot.",
                    "Add the lentils and simmer for 25 minutes.",
                    "Salt\t1 tsp",
                    "Pepper\t1/2 tsp",
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_header_is_not_part_of_the_text()
    {
        var outcome = Documents.Read(DocumentFixtures.StewDocx(), ImportFileKind.Docx);

        await Assert.That(outcome.Text).DoesNotContain("HEADER TEXT");
    }

    [Test]
    public async Task Text_inside_a_hyperlink_and_a_break_in_a_paragraph_are_kept_and_no_link_is_followed()
    {
        var link = new Hyperlink(new Run(new Text("see the notes"))) { Anchor = "notes" };
        var docx = DocumentFixtures.Docx(
            new Paragraph(
                new Run(new Text("First")),
                new Run(new Break()),
                new Run(new Text("Second"))
            ),
            new Paragraph(link)
        );

        var outcome = Documents.Read(docx, ImportFileKind.Docx);

        await Assert.That(outcome.Text).IsEqualTo("First\nSecond\nsee the notes");
    }

    [Test]
    public async Task A_document_with_no_text_has_nothing_to_read()
    {
        var outcome = Documents.Read(
            DocumentFixtures.Docx(DocumentFixtures.Paragraph("")),
            ImportFileKind.Docx
        );

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NothingReadable);
    }

    [Test]
    public async Task More_text_than_the_limit_is_too_long_and_is_not_cut()
    {
        var docx = DocumentFixtures.Docx(
            DocumentFixtures.Paragraph(new string('a', ImportRules.TextMaxLength + 1))
        );

        var outcome = Documents.Read(docx, ImportFileKind.Docx);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
    }

    [Test]
    public async Task A_zip_that_unpacks_to_far_more_than_it_declares_is_refused_without_being_read()
    {
        var bomb = DocumentFixtures.DocxBomb(120L * 1024 * 1024);

        var outcome = Documents.Read(bomb, ImportFileKind.Docx);

        await Assert.That(bomb.Length).IsLessThan(1024 * 1024);
        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLong);
    }

    [Test]
    public async Task A_zip_with_too_many_entries_is_not_a_word_file()
    {
        var many = DocumentFixtures.DocxWithEntries(ImportFileTypes.DocxMaxEntries);

        var outcome = Documents.Read(many, ImportFileKind.Docx);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task A_zip_that_is_not_a_word_file_and_an_old_doc_are_unreadable()
    {
        await Assert
            .That(Documents.Read(DocumentFixtures.PlainZip(), ImportFileKind.Docx).Failure)
            .IsEqualTo(ImportFailure.Unreadable);
        await Assert
            .That(Documents.Read(DocumentFixtures.LegacyDoc(), ImportFileKind.Docx).Failure)
            .IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task A_docx_whose_main_part_is_not_xml_is_unreadable_and_nothing_is_thrown()
    {
        var damaged = DocumentFixtures.DocxWithEntries(0);

        var outcome = Documents.Read(damaged, ImportFileKind.Docx);

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreadable);
    }

    [Test]
    public async Task Recipes_written_as_headed_paragraphs_with_blank_paragraphs_between_them_are_found_one_by_one()
    {
        var docx = DocumentFixtures.Docx(
            DocumentFixtures.Heading("Lentil Soup"),
            DocumentFixtures.Paragraph("Ingredients"),
            DocumentFixtures.ListItem("1 cup lentils"),
            DocumentFixtures.Paragraph("Method"),
            DocumentFixtures.ListItem("Simmer the lentils."),
            DocumentFixtures.Paragraph(""),
            DocumentFixtures.Heading("Pear Tart"),
            DocumentFixtures.Paragraph("Ingredients"),
            DocumentFixtures.ListItem("3 pears"),
            DocumentFixtures.Paragraph("Method"),
            DocumentFixtures.ListItem("Bake the tart.")
        );

        var outcome = Documents.Read(docx, ImportFileKind.Docx);
        var found = RecipeSplitter.FindSeveral(outcome.Text);

        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert.That(found.All(f => f.Steps == 1)).IsTrue();
    }
}
