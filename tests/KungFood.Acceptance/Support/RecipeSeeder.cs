using System.Text.Json;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

// Puts a recipe in the signed-in person's household through the API, as the person's own session.
public sealed class RecipeSeeder(Device device)
{
    private static readonly Dictionary<string, string> Headers = new() { ["X-KF-Request"] = "1" };

    public async Task AddAsync(string title, string ingredient, string step)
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
                DataObject = new
                {
                    title,
                    ingredientGroups = new[]
                    {
                        new
                        {
                            name = "Soup",
                            lines = new[] { new { text = ingredient, food = ingredient } },
                        },
                    },
                    stepGroups = new[] { new { name = "Cook", steps = new[] { step } } },
                },
            }
        );
        if (!created.Ok)
            throw new InvalidOperationException(
                $"Seeding the recipe failed: {await created.TextAsync()}"
            );
    }
}
