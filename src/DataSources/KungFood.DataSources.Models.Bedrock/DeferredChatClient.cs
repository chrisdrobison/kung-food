using Microsoft.Extensions.AI;

namespace KungFood.DataSources.Models.Bedrock;

/// <summary>
/// Builds the real client on first use, so starting the host reads no AWS credentials. A failure to build it
/// (no credentials, an unknown profile) is thrown by the call and tried again by the next one.
/// </summary>
internal sealed class DeferredChatClient(Func<IChatClient> create) : IChatClient
{
    private readonly Lazy<IChatClient> _inner = new(create, LazyThreadSafetyMode.PublicationOnly);

    public bool IsCreated => _inner.IsValueCreated;

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => _inner.Value.GetResponseAsync(messages, options, cancellationToken);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => _inner.Value.GetStreamingResponseAsync(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
        if (_inner.IsValueCreated)
            _inner.Value.Dispose();
    }
}
