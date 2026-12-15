using System.Text.Json;

namespace KungFood.Integration.Tests.OAuth;

internal sealed record McpAnswer(HttpResponseMessage Response, JsonElement? Message)
{
    public JsonElement Result => Message!.Value.GetProperty("result");

    public IEnumerable<string> ToolNames =>
        Result
            .GetProperty("tools")
            .EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()!);

    /// <summary>True when the server refused the call: a protocol error, or a result that says it is an error.</summary>
    public bool Refused =>
        Message is { } message
        && (
            message.TryGetProperty("error", out _)
            || (
                message.GetProperty("result").TryGetProperty("isError", out var isError)
                && isError.GetBoolean()
            )
        );
}
