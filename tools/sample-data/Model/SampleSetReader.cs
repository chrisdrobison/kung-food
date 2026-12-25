using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.SampleData.Model;

public static class SampleSetReader
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() },
    };

    public static SampleSet ReadFolder(string folder) =>
        new(
            ReadFile<List<RecipeData>>(Path.Combine(folder, "recipes.json")),
            ReadFile<HouseholdsData>(Path.Combine(folder, "households.json")),
            Path.Combine(folder, "photos")
        );

    public static LargeHouseholdData ReadLargeHousehold(string folder) =>
        ReadFile<LargeHouseholdData>(Path.Combine(folder, "large-household.json"));

    private static T ReadFile<T>(string path)
    {
        var name = Path.GetFileName(path);
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
                ?? throw new SampleDataException($"{name} is empty.");
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            throw new SampleDataException($"{name} cannot be read: {e.Message}");
        }
    }
}
