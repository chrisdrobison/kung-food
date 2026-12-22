using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>A chat client that answers from a script and records requests, with no network call.</summary>
internal sealed class ScriptedChatClient(Func<CancellationToken, Task<ChatResponse>> script)
    : IChatClient
{
    private readonly List<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> _requests =
    [];

    public IReadOnlyList<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> Requests =>
        _requests;

    public static ScriptedChatClient CreateReplying(
        string text,
        long inputTokens = 100,
        long outputTokens = 20
    ) =>
        new(_ =>
            Task.FromResult(
                new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
                {
                    Usage = new UsageDetails
                    {
                        InputTokenCount = inputTokens,
                        OutputTokenCount = outputTokens,
                    },
                }
            )
        );

    public static ScriptedChatClient CreateThrowing(Exception exception) =>
        new(_ => Task.FromException<ChatResponse>(exception));

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        _requests.Add(([.. messages], options));
        return script(cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
