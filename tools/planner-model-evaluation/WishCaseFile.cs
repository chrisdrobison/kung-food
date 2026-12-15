using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.PlannerModelEvaluation;

public static class WishCaseFile
{
    public static readonly IReadOnlyList<string> DefaultTags =
    [
        "Soup",
        "Pasta",
        "Salad",
        "Grill",
        "Slow cooker",
    ];

    private const string Filler = "Thanks for helping with this, it is much appreciated. ";

    public static IReadOnlyList<WishCase> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "cases", "wishes.json");
        var data = JsonSerializer.Deserialize<List<WishCaseData>>(
            File.ReadAllText(path),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() },
            }
        )!;
        return
        [
            .. data.Select(d => new WishCase(
                d.Id,
                d.Category,
                string.Concat(Enumerable.Repeat(Filler, d.FillerBefore))
                    + d.Text
                    + string.Concat(Enumerable.Repeat(Filler, d.FillerAfter)),
                d.Tags ?? DefaultTags,
                d.Days ?? Enum.GetValues<PlanDay>(),
                [.. (d.Expected ?? []).Select(PreferenceText.Parse)],
                d.NotUnderstood,
                d.Category.StartsWith("refusal", StringComparison.Ordinal) || d.Category == "mixed",
                d.Gap
            )),
        ];
    }
}
