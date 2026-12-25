using System.Text.Json;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ConnectClaudeJourney(Device device)
{
    private string? _token;

    private ILocator Section => device.Page.Locator("[data-mcp]");

    public async Task MakeTokenAsync(
        string name,
        bool canChangeTheShoppingList = false,
        bool canChangeTheMealPlan = false,
        bool canChangeRecipes = false,
        bool canChangeTheCookLog = false
    )
    {
        await OpenTokensAsync();
        await Section.Locator("[data-mcp-make-open]").ClickAsync();
        var dialog = device.Page.GetByRole(AriaRole.Dialog);
        await dialog.Locator("[data-mcp-name]").FillAsync(name);
        if (canChangeTheShoppingList)
            await dialog.Locator("[data-mcp-permission-shopping]").ClickAsync();
        if (canChangeTheMealPlan)
            await dialog.Locator("[data-mcp-permission-plan]").ClickAsync();
        if (canChangeRecipes)
            await dialog.Locator("[data-mcp-permission-recipes]").ClickAsync();
        if (canChangeTheCookLog)
            await dialog.Locator("[data-mcp-permission-cook-log]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => dialog.Locator("[data-mcp-make-button]").ClickAsync(),
            response =>
                response.Url.EndsWith("/access-tokens", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        _token = await Section.Locator("[data-mcp-token]").InputValueAsync();
    }

    public async Task ShouldShowTheTokenOnceAsync()
    {
        await Expect(Section.Locator("[data-mcp-shown-once]")).ToBeVisibleAsync();
        await Expect(Section.Locator("[data-mcp-address]"))
            .ToHaveValueAsync(new System.Text.RegularExpressions.Regex("/mcp$"));
        await Expect(Section.Locator("[data-mcp-command]"))
            .ToContainTextAsync($"claude mcp add --transport http kung-food");
        await Expect(Section.Locator("[data-mcp-command]")).ToContainTextAsync(_token!);
        await Expect(Section.Locator("[data-mcp-warning]"))
            .ToContainTextAsync("Whoever holds a token can do what it allows");
    }

    public async Task ShouldListToolsWithTheTokenAsync(int count)
    {
        var names = await ListToolNamesAsync(_token);
        if (names.Count != count)
            throw new Exception(
                $"The server listed {names.Count} tools, not {count}: {string.Join(", ", names)}."
            );
    }

    public Task AddToTheShoppingListWithTheTokenAsync(string text) =>
        CallAsync("update_shopping_list", new { changes = new[] { new { action = "add", text } } });

    public Task SaveRecipeWithTheTokenAsync(string title, string ingredient, string step) =>
        CallAsync(
            "save_recipe",
            new
            {
                title,
                ingredientGroups = new[] { new { lines = new[] { ingredient } } },
                stepGroups = new[] { new { steps = new[] { step } } },
            }
        );

    public async Task ShouldShowTheAssistantSourceAsync(string tokenName) =>
        await Expect(device.Page.Locator("[data-recipe-source-assistant]"))
            .ToContainTextAsync($"Saved by an assistant (token: {tokenName})");

    /// <summary>Plans the recipe, found by assistant search, on Wednesday of next week.</summary>
    public async Task AddToNextWeeksPlanWithTheTokenAsync(string title)
    {
        var search = await CallAsync("search_recipes", new { query = title });
        var recipeId = search
            .GetProperty("structuredContent")
            .GetProperty("recipes")[0]
            .GetProperty("id")
            .GetString();
        var wednesday = await device.Page.EvaluateAsync<string>(
            """
            () => {
              const day = new Date();
              const monday = new Date(day.getFullYear(), day.getMonth(), day.getDate() + 7 - ((day.getDay() + 6) % 7) + 2);
              const pad = (n) => String(n).padStart(2, '0');
              return `${monday.getFullYear()}-${pad(monday.getMonth() + 1)}-${pad(monday.getDate())}`;
            }
            """
        );
        await CallAsync(
            "commit_week_plan",
            new { date = wednesday, meals = new[] { new { day = wednesday, recipeId } } }
        );
    }

    /// <summary>Logs a cook for today, finding recipe and eater with assistant tools.</summary>
    public async Task LogCookWithTheTokenAsync(string title, string eaterName, string verdict)
    {
        var search = await CallAsync("search_recipes", new { query = title });
        var recipeId = search
            .GetProperty("structuredContent")
            .GetProperty("recipes")[0]
            .GetProperty("id")
            .GetString();
        var plan = await CallAsync("get_week_plan", new { });
        var eaterId = plan.GetProperty("structuredContent")
            .GetProperty("eaterRefs")
            .EnumerateArray()
            .First(e => e.GetProperty("name").GetString() == eaterName)
            .GetProperty("id")
            .GetString();
        var today = await device.Page.EvaluateAsync<string>(
            "() => new Date().toLocaleDateString('en-CA')"
        );
        await CallAsync(
            "log_cook",
            new
            {
                recipeId,
                date = today,
                verdicts = new[] { new { eaterId, verdict } },
            }
        );
    }

    private async Task<JsonElement> CallAsync(string tool, object arguments)
    {
        var response = await device.Api.PostAsync(
            new Uri(new Uri(device.Page.Url), "/mcp").AbsoluteUri,
            new()
            {
                Headers = new Dictionary<string, string>
                {
                    ["Accept"] = "application/json, text/event-stream",
                    ["Content-Type"] = "application/json",
                    ["Authorization"] = $"Bearer {_token}",
                },
                DataObject = new
                {
                    jsonrpc = "2.0",
                    id = 1,
                    method = "tools/call",
                    @params = new { name = tool, arguments },
                },
            }
        );
        await Expect(response).ToBeOKAsync();
        var body = await response.TextAsync();
        var json = body.Contains("data:", StringComparison.Ordinal)
            ? body.Split('\n')
                .First(l => l.StartsWith("data:", StringComparison.Ordinal))[5..]
                .Trim()
            : body;
        using var document = JsonDocument.Parse(json);
        var message = document.RootElement.Clone();
        if (
            message.TryGetProperty("error", out _)
            || !message.TryGetProperty("result", out var result)
            || (result.TryGetProperty("isError", out var failed) && failed.GetBoolean())
        )
            throw new Exception($"The server refused {tool}: {body}");
        return message.GetProperty("result");
    }

    public async Task ShouldRefuseWithoutATokenAsync()
    {
        var response = await ListToolsAsync(null);
        if (response.Status != 401)
            throw new Exception($"No token answered {response.Status}, not 401.");
    }

    public async Task ShouldRefuseTheTokenAsync()
    {
        var response = await ListToolsAsync(_token);
        if (response.Status != 401)
            throw new Exception($"The revoked token answered {response.Status}, not 401.");
    }

    public async Task RevokeTokenAsync(string name)
    {
        await OpenTokensAsync();
        await Section
            .GetByRole(AriaRole.Button, new() { Name = $"Revoke {name}", Exact = true })
            .ClickAsync();
        var confirm = device.Page.GetByRole(AriaRole.Dialog).Locator("[data-mcp-revoke-yes]");
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.Contains("/access-tokens/", StringComparison.Ordinal)
                && response.Request.Method == "DELETE"
        );
    }

    private async Task OpenTokensAsync()
    {
        var panel = await AccountPanels.OpenAsync(device, "apps");
        var toggle = panel.Locator("[data-mcp-token-open]");
        await Expect(toggle).ToBeVisibleAsync();
        if (await toggle.GetAttributeAsync("aria-expanded") == "false")
            await toggle.ClickAsync();
        await Expect(panel.Locator("[data-mcp][data-state='ready']")).ToBeVisibleAsync();
    }

    private async Task<List<string>> ListToolNamesAsync(string? token)
    {
        var response = await ListToolsAsync(token);
        await Expect(response).ToBeOKAsync();
        var body = await response.TextAsync();
        var json = body.Contains("data:", StringComparison.Ordinal)
            ? body.Split('\n')
                .First(l => l.StartsWith("data:", StringComparison.Ordinal))[5..]
                .Trim()
            : body;
        using var document = JsonDocument.Parse(json);
        return
        [
            .. document
                .RootElement.GetProperty("result")
                .GetProperty("tools")
                .EnumerateArray()
                .Select(t => t.GetProperty("name").GetString()!),
        ];
    }

    private Task<IAPIResponse> ListToolsAsync(string? token)
    {
        var headers = new Dictionary<string, string>
        {
            ["Accept"] = "application/json, text/event-stream",
            ["Content-Type"] = "application/json",
        };
        if (token is not null)
            headers["Authorization"] = $"Bearer {token}";
        return device.Api.PostAsync(
            new Uri(new Uri(device.Page.Url), "/mcp").AbsoluteUri,
            new()
            {
                Headers = headers,
                Data = """{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}""",
            }
        );
    }
}
