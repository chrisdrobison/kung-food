namespace KungFood.Kitchen.Tests;

public class ReadingAmountsAndUnitNames
{
    [Test]
    [Arguments("2", 2, 1)]
    [Arguments("1 1/2", 3, 2)]
    [Arguments("1-1/2", 3, 2)]
    [Arguments("1½", 3, 2)]
    [Arguments("½", 1, 2)]
    [Arguments("3/4", 3, 4)]
    [Arguments("2.5", 5, 2)]
    [Arguments(".25", 1, 4)]
    [Arguments(" 1  1/2 ", 3, 2)]
    [Arguments("1⁄3", 1, 3)]
    public async Task An_amount_text_is_read_to_an_exact_fraction(
        string text,
        int numerator,
        int denominator
    )
    {
        await Assert
            .That(IngredientLineParser.ParseAmount(text))
            .IsEqualTo(new Rational(numerator, denominator));
    }

    [Test]
    [Arguments("")]
    [Arguments("  ")]
    [Arguments("two")]
    [Arguments("1/0")]
    [Arguments("2 cups")]
    [Arguments("-1")]
    [Arguments("1/2 1/2")]
    [Arguments("1 1/2 3")]
    [Arguments("2x")]
    [Arguments("1,5")]
    public async Task Anything_that_is_not_one_amount_is_not_read(string text)
    {
        await Assert.That(IngredientLineParser.ParseAmount(text)).IsNull();
    }

    [Test]
    [Arguments("cup", "cup")]
    [Arguments("Cups", "cup")]
    [Arguments("tbsp.", "tbsp")]
    [Arguments("T", "tbsp")]
    [Arguments("t", "tsp")]
    [Arguments("fl oz", "floz")]
    [Arguments("fluid ounces", "floz")]
    [Arguments("grams", "g")]
    [Arguments("L", "l")]
    public async Task A_unit_name_is_resolved_as_the_parser_reads_it(string name, string code)
    {
        await Assert.That(IngredientLineParser.FindUnit(name)?.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("")]
    [Arguments("pinch")]
    [Arguments("cups of")]
    [Arguments("2 cups")]
    [Arguments("parsec")]
    public async Task A_word_that_is_not_a_unit_is_not_resolved(string name)
    {
        await Assert.That(IngredientLineParser.FindUnit(name)).IsNull();
    }
}
