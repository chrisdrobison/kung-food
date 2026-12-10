using System.Text.Json;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

// Puts a recipe in the signed-in person's household through the API, as the person's own session.
public sealed class RecipeSeeder(Device device)
{
    private static readonly Dictionary<string, string> Headers = new() { ["X-KF-Request"] = "1" };

    public Task AddAsync(string title, string ingredient, string step) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Soup",
                    lines = new[] { new { text = ingredient, food = (string?)ingredient } },
                },
            ],
            step
        );

    public Task AddAsync(string title, string ingredient, string step, string[] tags) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Soup",
                    lines = new[] { new { text = ingredient, food = (string?)ingredient } },
                },
            ],
            step,
            tags
        );

    public Task AddAsync(
        string title,
        IEnumerable<(string Group, string Ingredient)> ingredients
    ) =>
        PostAsync(
            title,
            ingredients
                .GroupBy(i => i.Group)
                .Select(g => new
                {
                    name = g.Key,
                    lines = g.Select(i => new { text = i.Ingredient, food = (string?)null })
                        .ToArray(),
                })
                .Cast<object>()
                .ToArray(),
            "Mix."
        );

    // Four steps; the third names the olive oil of the one ingredient line, which is 2 tbsp.
    public Task AddCookableAsync(string title) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Soup",
                    lines = new[]
                    {
                        new
                        {
                            @ref = "oil",
                            text = "2 tbsp olive oil",
                            quantity = new { numerator = 2, denominator = 1 },
                            unit = "tbsp",
                            food = "olive oil",
                        },
                    },
                },
            ],
            "Chop the onion.",
            stepGroups:
            [
                new
                {
                    name = "Cook",
                    steps = new object[]
                    {
                        new { text = "Chop the onion.", links = Array.Empty<object>() },
                        new { text = "Heat the pan.", links = Array.Empty<object>() },
                        new
                        {
                            text = "Add the olive oil.",
                            links = new[]
                            {
                                new
                                {
                                    lineRef = "oil",
                                    start = 8,
                                    length = 9,
                                },
                            },
                        },
                        new { text = "Serve hot.", links = Array.Empty<object>() },
                    },
                },
            ]
        );

    // Four steps; the third says to simmer for 30 minutes.
    public Task AddSimmeringAsync(string title) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Soup",
                    lines = new[] { new { text = "1 onion", food = (string?)"onion" } },
                },
            ],
            "Chop the onion.",
            stepGroups:
            [
                new
                {
                    name = (string?)null,
                    steps = new object[]
                    {
                        new { text = "Chop the onion.", links = Array.Empty<object>() },
                        new { text = "Heat the pan.", links = Array.Empty<object>() },
                        new { text = "Simmer for 30 minutes.", links = Array.Empty<object>() },
                        new { text = "Serve hot.", links = Array.Empty<object>() },
                    },
                },
            ]
        );

    private async Task PostAsync(
        string title,
        object[] ingredientGroups,
        string step,
        string[]? tags = null,
        object[]? stepGroups = null
    )
    {
        var households = await device.Api.GetAsync(
            "/api/households",
            new APIRequestContextOptions { Headers = Headers }
        );
        using var body = JsonDocument.Parse(await households.TextAsync());
        var household = body.RootElement[0].GetProperty("id").GetGuid();

        var created = await device.Api.PostAsync(
            $"/api/households/{household}/recipes",
            new APIRequestContextOptions
            {
                Headers = Headers,
                DataObject = new Dictionary<string, object?>
                {
                    ["title"] = title,
                    ["ingredientGroups"] = ingredientGroups,
                    ["stepGroups"] = stepGroups
                        ?? new object[]
                        {
                            new { name = "Cook", steps = new[] { new { text = step } } },
                        },
                    ["tags"] = tags,
                },
            }
        );
        if (!created.Ok)
            throw new InvalidOperationException(
                $"Seeding the recipe failed: {await created.TextAsync()}"
            );
    }
}
