using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace KungFood.Web.Tests;

/// <summary>
/// Raw JSON-RPC over the Streamable HTTP transport: one POST per message, the answer a JSON body or one server-sent event.
/// </summary>
internal static class McpWire
{
    public static async Task<McpAnswer> PostAsync(
        HttpClient client,
        string? authorization,
        string method,
        object? parameters = null
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(
                    new
                    {
                        jsonrpc = "2.0",
                        id = 1,
                        method,
                        @params = parameters,
                    }
                ),
                Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (authorization is not null)
            request.Headers.TryAddWithoutValidation("Authorization", authorization);

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        return new McpAnswer(response, body, ParseMessage(body));
    }

    public static Task<McpAnswer> CallAsync(
        HttpClient client,
        string token,
        string tool,
        object? arguments = null
    ) =>
        PostAsync(
            client,
            $"Bearer {token}",
            "tools/call",
            new { name = tool, arguments = arguments ?? new { } }
        );

    private static JsonElement? ParseMessage(string body)
    {
        var json = body.TrimStart().StartsWith('{')
            ? body
            : body.Split('\n')
                .Select(line => line.TrimEnd('\r'))
                .FirstOrDefault(line => line.StartsWith("data:"))
                ?[5..];
        return json is null ? null : JsonDocument.Parse(json).RootElement.Clone();
    }
}
