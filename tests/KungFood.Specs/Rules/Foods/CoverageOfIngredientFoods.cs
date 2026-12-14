using KungFood.Domain.Foods;

namespace KungFood.Specs.Rules.Foods;

// ingredient-foods.tsv: invented food texts, one to a line, each with the id of the food it is about or "-" for none.
public class CoverageOfIngredientFoods
{
    private sealed record Row(string Text, string? Expected);

    private static IReadOnlyList<Row> Rows() =>
        [
            .. File.ReadAllLines(
                    Path.Combine(AppContext.BaseDirectory, "Rules", "Foods", "ingredient-foods.tsv")
                )
                .Where(line => line.Length > 0)
                .Select(line => line.Split('\t'))
                .Select(parts => new Row(parts[0], parts[1] == "-" ? null : parts[1])),
        ];

    [Test]
    public async Task The_fixture_holds_at_least_two_hundred_foods_and_some_with_no_food()
    {
        var rows = Rows();

        await Assert.That(rows.Count).IsGreaterThanOrEqualTo(200);
        await Assert.That(rows.Count(r => r.Expected is null)).IsGreaterThanOrEqualTo(20);
        await Assert
            .That(
                rows.Where(r => r.Expected is not null).Select(r => r.Expected!).Distinct().Count()
            )
            .IsGreaterThan(150);
    }

    [Test]
    public async Task Every_expected_food_is_in_the_catalogue()
    {
        var catalogue = FoodSeed.Catalogue();

        await Assert
            .That(Rows().Where(r => r.Expected is not null && catalogue.Find(r.Expected) is null))
            .IsEmpty();
    }

    [Test]
    public async Task At_least_85_percent_of_the_texts_with_a_food_match_it_and_none_matches_a_wrong_food()
    {
        var catalogue = FoodSeed.Catalogue();
        var rows = Rows();
        var results = rows.Select(r => (Row: r, Got: catalogue.Match(r.Text)?.Id)).ToList();
        var withFood = results.Where(r => r.Row.Expected is not null).ToList();
        var right = withFood.Count(r => r.Got == r.Row.Expected);
        var wrong = results
            .Where(r => r.Got is not null && r.Got != r.Row.Expected)
            .Select(r => $"'{r.Row.Text}' matched {r.Got}, expected {r.Row.Expected ?? "none"}")
            .ToList();
        var missed = withFood
            .Where(r => r.Got is null)
            .Select(r => $"'{r.Row.Text}' matched nothing, expected {r.Row.Expected}")
            .ToList();

        await Assert.That(wrong).IsEmpty().Because(string.Join("; ", wrong));
        await Assert
            .That(right / (double)withFood.Count)
            .IsGreaterThanOrEqualTo(0.85)
            .Because($"{right} of {withFood.Count}; missed: {string.Join("; ", missed)}");
    }
}
