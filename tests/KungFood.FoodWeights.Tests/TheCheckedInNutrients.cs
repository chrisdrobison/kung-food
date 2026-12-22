using System.Text.Json;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.FoodWeights.Tests;

/// <summary>Checks that the checked-in nutrient files agree; the USDA files are not in the repository.</summary>
public class TheCheckedInNutrients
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

    private static IReadOnlyList<(string Id, Dictionary<string, string> Nutrients)> ReadNutrients()
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Data, "food-nutrients.json"))
        );
        return
        [
            .. document
                .RootElement.GetProperty("foods")
                .EnumerateArray()
                .Select(f =>
                    (
                        f.GetProperty("id").GetString()!,
                        f.GetProperty("nutrients")
                            .EnumerateObject()
                            .ToDictionary(p => p.Name, p => p.Value.GetString()!)
                    )
                ),
        ];
    }

    [Test]
    public async Task The_nutrients_file_has_a_food_for_every_mapping_and_no_other_sorted_by_id()
    {
        var mapping = WeightsBuilder
            .ReadMapping(Path.Combine(Data, "food-usda.json"))
            .Select(m => m.FoodId)
            .Order(StringComparer.Ordinal)
            .ToList();

        await Assert
            .That(ReadNutrients().Select(n => n.Id).ToList())
            .IsEquivalentTo(mapping, CollectionOrdering.Matching);
        await Assert.That(mapping.Count).IsGreaterThanOrEqualTo(200);
    }

    [Test]
    public async Task Every_food_has_the_six_nutrients_USDA_gives_all_of_and_only_known_keys_in_plain_decimals()
    {
        var keys = Enum.GetValues<Nutrient>().Select(NutrientKeys.GetKey).ToList();
        var always = new[]
        {
            "calories",
            "fat",
            "saturatedFat",
            "carbohydrate",
            "protein",
            "sodium",
        };

        foreach (var (id, nutrients) in ReadNutrients())
        {
            await Assert.That(nutrients.Keys.Except(keys)).IsEmpty().Because(id);
            await Assert.That(always.Except(nutrients.Keys)).IsEmpty().Because(id);
            await Assert
                .That(
                    nutrients.Values.All(v =>
                        v.Length > 0 && v.All(c => c is '.' or (>= '0' and <= '9'))
                    )
                )
                .IsTrue()
                .Because(id);
            await Assert
                .That(nutrients.Keys.Select(k => keys.IndexOf(k)))
                .IsEquivalentTo(
                    nutrients.Keys.Select(k => keys.IndexOf(k)).Order(),
                    CollectionOrdering.Matching
                )
                .Because($"{id} keys in table order");
        }
    }

    [Test]
    public async Task The_nutrients_file_has_unix_line_endings_and_ends_with_one()
    {
        var text = await File.ReadAllTextAsync(Path.Combine(Data, "food-nutrients.json"));

        await Assert.That(text).DoesNotContain("\r");
        await Assert.That(text).EndsWith("}\n");
    }
}
