namespace KungFood.Kitchen.Tests;

public class ShoppingSumTests
{
    public static IEnumerable<ShoppingFixtureRow> GetRows() => ShoppingFixtures.Rows;

    [Test]
    [MethodDataSource(nameof(GetRows))]
    public async Task Every_row_adds_up_as_the_golden_table_says(ShoppingFixtureRow row)
    {
        var amount = ShoppingSum.Sum(row.Lines, row.Portions, row.Unsized);

        await Assert.That(amount.Estimate).IsEqualTo(row.Expected.Estimate).Because(row.Id);
        await Assert.That(amount.Parts).IsEquivalentTo(row.Expected.Parts).Because(row.Id);
    }

    [Test]
    public async Task The_golden_table_has_its_rows_and_covers_each_outcome()
    {
        await Assert.That(GetRows().Count()).IsGreaterThanOrEqualTo(15);
        await Assert.That(GetRows().Count(r => r.Expected.Estimate)).IsGreaterThanOrEqualTo(3);
        await Assert
            .That(GetRows().Count(r => r.Expected.Parts.Count == 0))
            .IsGreaterThanOrEqualTo(1);
        await Assert
            .That(GetRows().Count(r => r.Expected.Parts.Count > 1))
            .IsGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task Doubling_every_line_doubles_every_part_exactly()
    {
        foreach (var row in GetRows())
        {
            var doubled = ShoppingSum.Sum(
                [.. row.Lines.Select(l => l with { Quantity = l.Quantity?.Scale(2) })],
                row.Portions,
                row.Unsized
            );

            await Assert.That(doubled.Estimate).IsEqualTo(row.Expected.Estimate).Because(row.Id);
            await Assert
                .That(doubled.Parts)
                .IsEquivalentTo([.. row.Expected.Parts.Select(p => p.Scale(2))])
                .Because(row.Id);
        }
    }

    [Test]
    public async Task The_order_of_the_lines_does_not_change_the_answer()
    {
        foreach (var row in GetRows())
        {
            var reversed = ShoppingSum.Sum([.. row.Lines.Reverse()], row.Portions, row.Unsized);

            await Assert.That(reversed.Estimate).IsEqualTo(row.Expected.Estimate).Because(row.Id);
            await Assert.That(reversed.Parts).IsEquivalentTo(row.Expected.Parts).Because(row.Id);
        }
    }
}
