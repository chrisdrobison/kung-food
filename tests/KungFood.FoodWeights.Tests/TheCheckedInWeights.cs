using System.Text.Json;
using TUnit.Assertions.Enums;

namespace KungFood.FoodWeights.Tests;

/// <summary>Checks that the checked-in weight files agree; the USDA files are not in the repository.</summary>
public class TheCheckedInWeights
{
    private static readonly string Data = Path.Combine(
        FindRepositoryRoot(),
        "src",
        "KungFood.Domain",
        "Data"
    );

    private static string FindRepositoryRoot()
    {
        for (
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent
        )
            if (File.Exists(Path.Combine(directory.FullName, "KungFood.slnx")))
                return directory.FullName;
        throw new InvalidOperationException("The repository root was not found.");
    }

    private static IReadOnlyList<(string Id, int FdcId)> ReadWeights()
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Data, "food-weights.json"))
        );
        return
        [
            .. document
                .RootElement.GetProperty("foods")
                .EnumerateArray()
                .Select(f => (f.GetProperty("id").GetString()!, f.GetProperty("fdcId").GetInt32())),
        ];
    }

    [Test]
    public async Task The_weights_file_has_a_food_for_every_mapping_with_the_same_USDA_id_and_no_other()
    {
        var mapping = WeightsBuilder
            .ReadMapping(Path.Combine(Data, "food-usda.json"))
            .Select(m => (m.FoodId, m.FdcId))
            .Order()
            .ToList();

        await Assert.That(ReadWeights().Order().ToList()).IsEquivalentTo(mapping);
        await Assert.That(mapping.Count).IsGreaterThanOrEqualTo(200);
    }

    [Test]
    public async Task Every_mapped_food_is_in_the_catalogue_and_sorted_by_id()
    {
        var catalogue = WeightsBuilder.ReadCatalogueIds(Path.Combine(Data, "foods.json"));
        var ids = ReadWeights().Select(w => w.Id).ToList();

        await Assert.That(ids.Where(id => !catalogue.Contains(id))).IsEmpty();
        await Assert
            .That(ids)
            .IsEquivalentTo(ids.Order(StringComparer.Ordinal), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_mapping_gives_a_description_for_every_food_so_a_person_can_review_it()
    {
        var mapping = WeightsBuilder.ReadMapping(Path.Combine(Data, "food-usda.json"));

        await Assert.That(mapping.Where(m => string.IsNullOrWhiteSpace(m.Description))).IsEmpty();
        await Assert.That(mapping.Select(m => m.FdcId).Distinct().Count()).IsGreaterThan(200);
    }

    [Test]
    public async Task The_weights_file_has_unix_line_endings_and_ends_with_one()
    {
        var text = await File.ReadAllTextAsync(Path.Combine(Data, "food-weights.json"));

        await Assert.That(text).DoesNotContain("\r");
        await Assert.That(text).EndsWith("}\n");
    }
}
