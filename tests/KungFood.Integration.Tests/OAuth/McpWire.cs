using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace KungFood.Integration.Tests.OAuth;

// JSON-RPC over the Streamable HTTP transport as a client sends it: one POST per message.
internal static class McpWire
{
    public static async Task<McpAnswer> PostAsync(
        Uri baseAddress,
        string? bearer,
        string method,
        object? parameters = null
    )
    {
        using var http = new HttpClient { BaseAddress = baseAddress };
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
        if (bearer is not null)
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");

        var response = await http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        var json = body.TrimStart().StartsWith('{')
            ? body
            : body.Split('\n')
                .Select(line => line.TrimEnd('\r'))
                .FirstOrDefault(line => line.StartsWith("data:"))
                ?[5..];
        return new McpAnswer(
            response,
            json is null ? null : JsonDocument.Parse(json).RootElement.Clone()
        );
    }

    public static Task<McpAnswer> ListToolsAsync(Uri baseAddress, string? bearer) =>
        PostAsync(baseAddress, bearer, "tools/list");

    public static Task<McpAnswer> CallAsync(
        Uri baseAddress,
        string? bearer,
        string tool,
        object? arguments = null
    ) =>
        PostAsync(
            baseAddress,
            bearer,
            "tools/call",
            new { name = tool, arguments = arguments ?? new { } }
        );
}
