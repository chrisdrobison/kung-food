namespace KungFood.StandIns;

public sealed record RecordedChatRequest(
    string Method,
    string Path,
    string Authorization,
    string Body
)
{
    public string Cookie { get; init; } = "";

    /// <summary>The name of the JSON schema the request asks the answer to follow, or an empty string.</summary>
    public string SchemaName =>
        Read(root =>
            root.GetProperty("response_format")
                .GetProperty("json_schema")
                .GetProperty("name")
                .GetString()
        );

    /// <summary>The text of the last user message.</summary>
    public string UserText =>
        Read(root =>
            root.GetProperty("messages")
                .EnumerateArray()
                .Where(message => message.GetProperty("role").GetString() == "user")
                .Select(message => message.GetProperty("content"))
                .Select(content =>
                    content.ValueKind == System.Text.Json.JsonValueKind.String
                        ? content.GetString()
                        : content.GetRawText()
                )
                .LastOrDefault()
        );

    private string Read(Func<System.Text.Json.JsonElement, string?> pick)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(Body);
            return pick(document.RootElement) ?? "";
        }
        catch (Exception exception)
            when (exception
                    is System.Text.Json.JsonException
                        or KeyNotFoundException
                        or InvalidOperationException
            )
        {
            return "";
        }
    }
}
