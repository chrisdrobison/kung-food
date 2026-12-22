using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class LineScaleModeFixtures
{
    public static IReadOnlyList<LineScaleModeFixtureRow> Rows { get; } = Load();

    private static List<LineScaleModeFixtureRow> Load()
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "fixtures",
            "scale-modes",
            "line-modes.json"
        );
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return
        [
            .. document
                .RootElement.GetProperty("rows")
                .EnumerateArray()
                .Select(row => new LineScaleModeFixtureRow(
                    row.GetProperty("id").GetString()!,
                    Enum.Parse<ScaleMode>(row.GetProperty("foodMode").GetString()!, true),
                    row.GetProperty("lineNote").GetString(),
                    Enum.Parse<ScaleMode>(row.GetProperty("expect").GetString()!, true)
                )),
        ];
    }
}
