using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace KungFood.Web.Tests;

internal sealed record McpAnswer(HttpResponseMessage Response, string Body, JsonElement? Message)
{
    public JsonElement Result => Message!.Value.GetProperty("result");

    public bool IsToolError => Result.TryGetProperty("isError", out var flag) && flag.GetBoolean();

    public string Text =>
        string.Join(
            "\n",
            Result
                .GetProperty("content")
                .EnumerateArray()
                .Select(c => c.GetProperty("text").GetString())
        );

    public JsonElement Structured => Result.GetProperty("structuredContent");
}
