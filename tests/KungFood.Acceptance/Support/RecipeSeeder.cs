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

    // One ingredient and a long method, for a page that has to be scrolled to read it all.
    public Task AddWithStepsAsync(string title, string ingredient, int steps) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Soup",
                    lines = new[] { new { text = ingredient, food = (string?)ingredient } },
                },
            ],
            "Mix.",
            stepGroups:
            [
                new
                {
                    name = "Cook",
                    steps = Enumerable
                        .Range(1, steps)
                        .Select(n =>
                            (object)
                                new
                                {
                                    text = $"Step {n}: stir the pot slowly, scrape the bottom, check the heat and taste before you go on to the next one.",
                                    links = Array.Empty<object>(),
                                }
                        )
                        .ToArray(),
                },
            ]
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

    // Flour in cups, butter in grams and a line no food matches, for a recipe that makes the given servings.
    public Task AddWeighableAsync(
        string title,
        int servings,
        string flour,
        string butter,
        string unweighable
    ) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Dough",
                    lines = new object[]
                    {
                        new
                        {
                            text = flour,
                            quantity = new { numerator = 2, denominator = 1 },
                            unit = "cup",
                            food = "all-purpose flour",
                        },
                        new
                        {
                            text = butter,
                            quantity = new { numerator = 200, denominator = 1 },
                            unit = "g",
                            food = "butter",
                        },
                        new
                        {
                            text = unweighable,
                            quantity = new { numerator = 1, denominator = 1 },
                            unit = "cup",
                            food = "dragon fruit nectar",
                        },
                    },
                },
            ],
            "Mix.",
            recipeYield: new
            {
                amount = new { numerator = servings, denominator = 1 },
                unit = "servings",
            }
        );

    // One line with an exact amount of a catalogue food, for a recipe the shopping list can add up.
    public Task AddMeasuredAsync(string title, int amount, string unit, string food, string text) =>
        PostAsync(
            title,
            [
                new
                {
                    name = "Ingredients",
                    lines = new object[]
                    {
                        new
                        {
                            text,
                            quantity = new { numerator = amount, denominator = 1 },
                            unit,
                            food,
                        },
                    },
                },
            ],
            "Mix."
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
        object[]? stepGroups = null,
        object? recipeYield = null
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
                    ["yield"] = recipeYield,
                },
            }
        );
        if (!created.Ok)
            throw new InvalidOperationException(
                $"Seeding the recipe failed: {await created.TextAsync()}"
            );
    }
}
