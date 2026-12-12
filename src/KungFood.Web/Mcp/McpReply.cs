using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

/// <summary>What a tool answers: readable text and the same facts as structured content, or an error the assistant can act on.</summary>
internal static class McpReply
{
    public static CallToolResult Success<T>(string text, T structured) =>
        new()
        {
            Content = [new TextContentBlock { Text = text }],
            StructuredContent = JsonSerializer.SerializeToElement(
                structured,
                McpJsonUtilities.DefaultOptions
            ),
        };

    public static CallToolResult Error(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
}
