namespace KungFood.Kitchen.Tests;

public class IngredientLineParserTests
{
    public static IEnumerable<ParserFixtureRow> GetRows() => ParserFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_parses_as_the_golden_table_says(ParserFixtureRow row)
    {
        var parsed = IngredientLineParser.Parse(row.Input);

        await Assert
            .That(ParserFixtures.Describe(parsed))
            .IsEqualTo(row.Expected)
            .Because($"row '{row.Id}'");
        await Assert.That(parsed.Original).IsEqualTo(row.Input).Because($"row '{row.Id}' original");
    }

    [Test]
    public async Task The_parser_rows_are_loaded()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(60);
    }

    [Test]
    public async Task One_and_a_half_is_exactly_three_halves()
    {
        var parsed = IngredientLineParser.Parse("1 1/2 cups flour, sifted");

        await Assert.That(parsed.Quantity).IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Cup));
        await Assert.That(parsed.Food).IsEqualTo("flour");
        await Assert.That(parsed.Note).IsEqualTo("sifted");
    }
}
