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

    private async Task PostAsync(
        string title,
        object[] ingredientGroups,
        string step,
        string[]? tags = null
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
                    ["stepGroups"] = new[]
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
