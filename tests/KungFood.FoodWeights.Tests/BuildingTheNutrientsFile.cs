using KungFood.Kitchen;

namespace KungFood.FoodWeights.Tests;

public class BuildingTheNutrientsFile
{
    private static readonly string Usda = Path.Combine(AppContext.BaseDirectory, "Usda");

    private static readonly IReadOnlyList<FoodMapping> Mapping =
    [
        new("flour", 900001, "Flour, test blend"),
        new("onion", 900002, "Onions, test bulb, raw"),
        new("garlic", 900003, "Garlic, test clove, raw"),
        new("spice", 900004, "Spice, test powder"),
        new("soup", 900005, "Soup, \"quoted\", test, canned"),
    ];

    private static readonly IReadOnlySet<string> Catalogue = new HashSet<string>
    {
        "flour",
        "onion",
        "garlic",
        "spice",
        "soup",
        "butter",
    };

    private static NutrientsResult Build(
        IReadOnlyList<FoodMapping>? mapping = null,
        string? folder = null
    ) => NutrientsBuilder.Build(folder ?? Usda, mapping ?? Mapping, Catalogue);

    /// <summary>Builds from a copy of the invented folder with one file rewritten.</summary>
    private static NutrientsResult BuildWith(string file, Func<string, string> edit)
    {
        var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var path in Directory.GetFiles(Usda, "*.csv"))
                File.Copy(path, Path.Combine(folder, Path.GetFileName(path)));
            var target = Path.Combine(folder, file);
            File.WriteAllText(target, edit(File.ReadAllText(target)));
            return Build(folder: folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public async Task The_output_is_the_checked_in_expected_file_byte_for_byte()
    {
        var expected = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Expected", "food-nutrients.json")
        );

        await Assert.That(Build().Json).IsEqualTo(expected);
    }

    [Test]
    public async Task Running_it_again_on_the_same_files_gives_the_same_bytes()
    {
        var first = Build().Json;
        var second = Build().Json;

        await Assert.That(second).IsEqualTo(first);
        await Assert.That(first).DoesNotContain("\r");
        await Assert.That(first).EndsWith("}\n");
    }

    [Test]
    public async Task The_order_of_the_mapping_does_not_change_the_output()
    {
        var reordered = Build([.. Mapping.Reverse()]).Json;

        await Assert.That(reordered).IsEqualTo(Build().Json);
    }

    [Test]
    public async Task The_report_counts_the_foods_that_have_each_nutrient()
    {
        var report = Build().Report;

        await Assert.That(report.MappedFoods).IsEqualTo(5);
        await Assert.That(report.FoodsWithNutrients).IsEqualTo(4);
        await Assert.That(report.FoodsWith[Nutrient.Calories]).IsEqualTo(4);
        await Assert.That(report.FoodsWith[Nutrient.Sugars]).IsEqualTo(2);
        await Assert.That(report.FoodsWith.GetValueOrDefault(Nutrient.Fiber)).IsEqualTo(4);
        await Assert.That(report.FormatText()).Contains("foods with sugars: 2");
    }

    [Test]
    public async Task A_nutrient_with_no_row_is_left_out_not_written_as_zero()
    {
        var json = Build().Json;

        await Assert.That(json).Contains("{\"id\": \"spice\", \"nutrients\": {}}");
        await Assert.That(json).DoesNotContain("\"calcium\"");
    }

    [Test]
    public async Task A_name_that_changed_fails()
    {
        var failure = await Assert
            .That(() => BuildWith("nutrient.csv", t => t.Replace("Total lipid (fat)", "Total fat")))
            .Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("1004").And.Contains("Total fat");
    }

    [Test]
    public async Task A_unit_that_changed_fails()
    {
        var failure = await Assert
            .That(() =>
                BuildWith("nutrient.csv", t =>
                    t.Replace("\"Sodium, Na\",\"MG\"", "\"Sodium, Na\",\"G\"")
                )
            )
            .Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("1093").And.Contains("MG");
    }

    [Test]
    public async Task A_nutrient_id_missing_from_the_nutrient_file_fails()
    {
        var failure = await Assert
            .That(() =>
                BuildWith("nutrient.csv", t =>
                    string.Join('\n', t.Split('\n').Where(l => !l.StartsWith("\"2000\"")))
                )
            )
            .Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("2000");
    }

    [Test]
    public async Task An_amount_that_is_not_a_plain_number_fails()
    {
        await Assert
            .That(() => BuildWith("food_nutrient.csv", t => t.Replace("\"364\"", "\"-364\"")))
            .Throws<WeightsException>();
        await Assert
            .That(() => BuildWith("food_nutrient.csv", t => t.Replace("\"364\"", "\"3e2\"")))
            .Throws<WeightsException>();
    }

    [Test]
    public async Task Two_rows_for_one_food_and_nutrient_fail()
    {
        var failure = await Assert
            .That(() =>
                BuildWith("food_nutrient.csv", t =>
                    t + "\"30\",\"900001\",\"1008\",\"365\",\"1\",\"46\",\"\",\"\",\"\",\"\",\"\"\n"
                )
            )
            .Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("900001").And.Contains("1008");
    }

    [Test]
    public async Task A_food_that_is_not_in_the_catalogue_fails()
    {
        var unknown = new FoodMapping[] { new("dragon-scales", 900001, "Flour, test blend") };

        await Assert.That(() => Build(unknown)).Throws<WeightsException>();
    }

    [Test]
    public async Task A_description_that_changed_fails()
    {
        var changed = new FoodMapping[] { new("flour", 900001, "Flour, an older description") };

        await Assert.That(() => Build(changed)).Throws<WeightsException>();
    }
}
