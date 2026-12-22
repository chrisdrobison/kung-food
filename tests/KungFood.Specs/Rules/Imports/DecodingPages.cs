using System.Text;
using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class DecodingPages
{
    private const string Words = "Crème brûlée — 1½ cups";

    private static byte[] EncodeText(string text, string encoding) =>
        CodePagesEncodingProvider.Instance.GetEncoding(encoding)!.GetBytes(text);

    [Test]
    public async Task A_byte_order_mark_wins_over_a_charset_the_site_named()
    {
        byte[] content = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Words)];

        await Assert.That(PageText.Decode(content, "windows-1252")).IsEqualTo(Words);
    }

    [Test]
    public async Task A_utf_16_page_is_read_from_its_byte_order_mark()
    {
        byte[] content = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Words)];

        await Assert.That(PageText.Decode(content)).IsEqualTo(Words);
    }

    [Test]
    public async Task The_charset_the_site_named_wins_over_one_the_page_declares()
    {
        var content = EncodeText($"<meta charset=\"utf-8\">{Words}", "windows-1252");

        await Assert
            .That(PageText.Decode(content, "windows-1252"))
            .IsEqualTo($"<meta charset=\"utf-8\">{Words}");
    }

    [Test]
    [Arguments("<meta charset=\"windows-1252\">")]
    [Arguments("<meta charset=windows-1252>")]
    [Arguments("<META CHARSET='Windows-1252'>")]
    [Arguments("<meta http-equiv=\"Content-Type\" content=\"text/html; charset=windows-1252\">")]
    [Arguments("<meta content=\"text/html; charset=iso-8859-1\" http-equiv=\"content-type\">")]
    public async Task A_page_that_names_no_charset_is_read_as_the_meta_tag_in_its_first_kilobyte_says(
        string declaration
    )
    {
        var content = EncodeText(
            $"<html><head>{declaration}</head><body>{Words}</body></html>",
            "windows-1252"
        );

        await Assert.That(PageText.Decode(content)).Contains(Words);
    }

    [Test]
    public async Task A_declaration_after_the_first_kilobyte_is_not_read()
    {
        var padding = new string(' ', 1100);
        var content = EncodeText($"{padding}<meta charset=\"windows-1252\">é", "windows-1252");

        await Assert.That(PageText.Decode(content)).Contains("�");
    }

    [Test]
    public async Task A_page_with_no_charset_anywhere_is_read_as_utf_8()
    {
        var content = Encoding.UTF8.GetBytes($"<html>{Words}</html>");

        await Assert.That(PageText.Decode(content)).IsEqualTo($"<html>{Words}</html>");
    }

    [Test]
    [Arguments("x-no-such-charset")]
    [Arguments("")]
    [Arguments("   ")]
    public async Task An_unknown_or_empty_charset_falls_back_to_utf_8(string charset)
    {
        var content = Encoding.UTF8.GetBytes(Words);

        await Assert.That(PageText.Decode(content, charset)).IsEqualTo(Words);
    }

    [Test]
    public async Task An_unknown_charset_in_a_meta_tag_falls_back_to_utf_8()
    {
        var content = Encoding.UTF8.GetBytes($"<meta charset=\"nonsense-9\">{Words}");

        await Assert.That(PageText.Decode(content)).Contains(Words);
    }

    [Test]
    public async Task A_quoted_charset_from_the_content_type_is_read()
    {
        await Assert
            .That(PageText.Decode(EncodeText(Words, "windows-1252"), "\"windows-1252\""))
            .IsEqualTo(Words);
    }

    [Test]
    public async Task A_meta_tag_that_says_utf_16_in_ascii_compatible_markup_is_read_as_utf_8()
    {
        var content = Encoding.UTF8.GetBytes($"<meta charset=\"utf-16\">{Words}");

        await Assert.That(PageText.Decode(content)).Contains(Words);
    }

    [Test]
    public async Task Empty_content_is_empty_text()
    {
        await Assert.That(PageText.Decode([], "utf-8")).IsEqualTo("");
    }
}
