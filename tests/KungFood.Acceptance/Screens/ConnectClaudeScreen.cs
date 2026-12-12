using System.Text.Json;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ConnectClaudeScreen(Device device)
{
    private string? _token;

    private ILocator Section => device.Page.Locator("[data-mcp]");

    public async Task MakeAsync(string name, bool canChangeTheShoppingList = false)
    {
        await Section.Locator("[data-mcp-name]").ScrollIntoViewIfNeededAsync();
        await Section.Locator("[data-mcp-name]").FillAsync(name);
        if (canChangeTheShoppingList)
            await Section.Locator("[data-mcp-permission-change]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => Section.Locator("[data-mcp-make-button]").ClickAsync(),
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
        await Expect(Section.Locator("[data-mcp-warning]")).ToContainTextAsync("can read");
    }

    public async Task ShouldListToolsWithTheTokenAsync(int count)
    {
        var names = await ToolNamesAsync(_token);
        if (names.Count != count)
            throw new Exception(
                $"The server listed {names.Count} tools, not {count}: {string.Join(", ", names)}."
            );
    }

    public async Task AddToTheShoppingListWithTheTokenAsync(string text)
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
                    @params = new
                    {
                        name = "update_shopping_list",
                        arguments = new { changes = new[] { new { action = "add", text } } },
                    },
                },
            }
        );
        await Expect(response).ToBeOKAsync();
        var body = await response.TextAsync();
        if (
            body.Contains("\"isError\":true", StringComparison.Ordinal)
            || body.Contains("\"error\"", StringComparison.Ordinal)
        )
            throw new Exception($"The server refused the change: {body}");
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

    public async Task RevokeAsync(string name)
    {
        await Section
            .Locator("[data-mcp-token-row]", new() { HasText = name })
            .Locator("[data-mcp-revoke]")
            .ClickAsync();
        var confirm = device.Page.GetByRole(AriaRole.Dialog).Locator("[data-mcp-revoke-yes]");
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.Contains("/access-tokens/", StringComparison.Ordinal)
                && response.Request.Method == "DELETE"
        );
    }

    private async Task<List<string>> ToolNamesAsync(string? token)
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
