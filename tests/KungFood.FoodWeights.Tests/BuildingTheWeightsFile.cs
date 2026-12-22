namespace KungFood.FoodWeights.Tests;

public class BuildingTheWeightsFile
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

    private static WeightsResult Build(IReadOnlyList<FoodMapping>? mapping = null) =>
        WeightsBuilder.Build(Usda, mapping ?? Mapping, Catalogue);

    [Test]
    public async Task The_output_is_the_checked_in_expected_file_byte_for_byte()
    {
        var expected = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Expected", "food-weights.json")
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
    public async Task The_report_counts_the_rows_read_kept_and_dropped_by_reason()
    {
        var report = Build().Report;

        await Assert.That(report.MappedFoods).IsEqualTo(5);
        await Assert.That(report.FoodsWithPortions).IsEqualTo(4);
        await Assert.That(report.RowsRead).IsEqualTo(20);
        await Assert.That(report.Dropped[DropReason.WeightUnit]).IsEqualTo(1);
        await Assert.That(report.Dropped[DropReason.Serving]).IsEqualTo(1);
        await Assert.That(report.Dropped[DropReason.Package]).IsEqualTo(2);
        await Assert.That(report.Dropped[DropReason.UnreadableDetail]).IsEqualTo(1);
        await Assert.That(report.Dropped[DropReason.OtherMeasure]).IsEqualTo(1);
        await Assert.That(report.Dropped[DropReason.BadNumber]).IsEqualTo(1);
        await Assert.That(report.Dropped[DropReason.Duplicate]).IsEqualTo(3);
        await Assert.That(report.RowsKept).IsEqualTo(report.RowsRead - 10);
        await Assert.That(report.FormatText()).Contains("rows dropped, Duplicate: 3");
    }

    [Test]
    public async Task A_row_of_a_food_that_is_not_mapped_is_ignored()
    {
        var json = Build().Json;

        await Assert.That(json).DoesNotContain("900006");
    }

    [Test]
    public async Task A_mapped_id_that_is_not_in_the_usda_files_fails()
    {
        var missing = new FoodMapping[] { new("butter", 999999, "Butter, salted") };

        var failure = await Assert
            .That(() => Build([.. Mapping, .. missing]))
            .Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("999999").And.Contains("not in food.csv");
    }

    [Test]
    public async Task A_description_that_changed_fails()
    {
        var changed = new FoodMapping[] { new("flour", 900001, "Flour, an older description") };

        var failure = await Assert.That(() => Build(changed)).Throws<WeightsException>();

        await Assert
            .That(failure!.Message)
            .Contains("Flour, an older description")
            .And.Contains("Flour, test blend");
    }

    [Test]
    public async Task A_description_differing_only_in_case_still_fails()
    {
        var changed = new FoodMapping[] { new("flour", 900001, "flour, test blend") };

        await Assert.That(() => Build(changed)).Throws<WeightsException>();
    }

    [Test]
    public async Task A_food_that_is_not_in_the_catalogue_fails()
    {
        var unknown = new FoodMapping[] { new("dragon-scales", 900001, "Flour, test blend") };

        var failure = await Assert.That(() => Build(unknown)).Throws<WeightsException>();

        await Assert.That(failure!.Message).Contains("dragon-scales");
    }

    [Test]
    public async Task A_food_mapped_twice_fails()
    {
        var twice = new FoodMapping[]
        {
            new("flour", 900001, "Flour, test blend"),
            new("flour", 900002, "Onions, test bulb, raw"),
        };

        await Assert.That(() => Build(twice)).Throws<WeightsException>();
    }
}
