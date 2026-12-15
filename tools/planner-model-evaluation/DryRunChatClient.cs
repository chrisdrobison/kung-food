using Microsoft.Extensions.AI;

namespace KungFood.PlannerModelEvaluation;

/// <summary>A stand-in model for <c>--dry-run</c>: it answers with whatever text it was prepared with, or fails to be reached when given none.</summary>
public sealed class DryRunChatClient : IChatClient
{
    private string? _answer;

    public Dictionary<string, string> Schemas { get; } = [];

    public void Prepare(string? answer) => _answer = answer;

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            options?.ResponseFormat is ChatResponseFormatJson
            {
                SchemaName: { } name,
                Schema: { } schema
            }
        )
            Schemas[name] = schema.GetRawText();
        if (_answer is null)
            throw new InvalidOperationException("dry run: the provider cannot be reached");
        return Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, _answer))
            {
                Usage = new UsageDetails
                {
                    InputTokenCount = messages.Sum(m => m.Text.Length) / 4,
                    OutputTokenCount = _answer.Length / 4,
                },
            }
        );
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
