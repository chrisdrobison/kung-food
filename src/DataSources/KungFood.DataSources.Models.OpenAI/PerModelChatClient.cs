using System.Collections.Concurrent;
using Microsoft.Extensions.AI;
using OpenAI;

namespace KungFood.DataSources.Models.OpenAI;

/// <summary>An OpenAI chat client is bound to one model, so this keeps one per model the gateway asks for.</summary>
internal sealed class PerModelChatClient(OpenAIClient client) : IChatClient
{
    private readonly ConcurrentDictionary<string, IChatClient> _byModel = new();

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => For(options).GetResponseAsync(messages, options, cancellationToken);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => For(options).GetStreamingResponseAsync(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
        foreach (var chat in _byModel.Values)
            chat.Dispose();
    }

    private IChatClient For(ChatOptions? options) =>
        _byModel.GetOrAdd(
            options?.ModelId
                ?? throw new InvalidOperationException("A call to the model names no model."),
            model => client.GetChatClient(model).AsIChatClient()
        );
}
