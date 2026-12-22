using CsCheck;

namespace KungFood.Kitchen.Tests;

public class IngredientLineParserPropertyTests
{
    private static readonly string[] Pieces =
    [
        "1",
        "0",
        "2",
        "10",
        "1/2",
        "1/0",
        "3/4",
        "0.5",
        ".5",
        "1.",
        ",",
        ".",
        "(",
        ")",
        "()",
        " ",
        "  ",
        "\t",
        " ",
        "½",
        "⅔",
        "⁄",
        "-",
        "–",
        "—",
        "to",
        " to ",
        "of",
        "cup",
        "cups",
        "c",
        "T",
        "t",
        "tbsp",
        "fl",
        "oz",
        "fl oz",
        "g",
        "kg",
        "ml",
        "L",
        "can",
        "(14 oz)",
        "salt",
        "eggs",
        "to taste",
        "flour",
        "sifted",
        "🍅",
        "99999999999999999999999",
    ];

    private static Gen<string> Lines { get; } =
        Gen.Frequency(
            (3, Gen.OneOf(Pieces).List[0, 14].Select(parts => string.Concat(parts))),
            (1, Gen.String)
        );

    [Test]
    public void Parsing_any_text_never_throws_and_keeps_the_original_unchanged()
    {
        Lines.AssertHolds(text =>
            IngredientLineParser.Parse(text).Original == text ? null : "the original text changed"
        );
    }

    [Test]
    public void An_unparsed_line_has_no_parts_and_a_parsed_line_has_food_and_no_empty_note()
    {
        Lines.AssertHolds(text =>
        {
            var parsed = IngredientLineParser.Parse(text);
            return parsed.IsParsed
                ? parsed.Food!.Length > 0 && parsed.Note is not { Length: 0 }
                    ? null
                    : "a parsed line has empty food or an empty note"
                : parsed is { Quantity: null, Food: null, Note: null }
                    ? null
                    : "an unparsed line has parts";
        });
    }

    [Test]
    public void Parsing_the_same_text_twice_gives_the_same_result()
    {
        Lines.AssertHolds(text =>
            IngredientLineParser.Parse(text) == IngredientLineParser.Parse(text)
                ? null
                : "two parses differ"
        );
    }
}
