using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Models;

/// <summary>
/// The one <see cref="IModelGateway"/>, over whichever <see cref="IChatClient"/> the host registered.
/// A failure to reach or authenticate with the provider is "unavailable"; an answer that does not
/// deserialize strictly into the requested type is "non-conforming". It makes one call and never retries.
/// </summary>
internal sealed class ChatClientModelGateway(
    ModelsOptions options,
    IChatClient? client,
    ILogger<ChatClientModelGateway> logger
) : IModelGateway
{
    public bool IsConfigured => options.Provider != ModelProvider.None && client is not null;

    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly AIJsonSchemaCreateOptions SchemaOptions = new()
    {
        TransformOptions = new AIJsonSchemaTransformOptions
        {
            DisallowAdditionalProperties = true,
            RequireAllProperties = true,
        },
    };

    private static readonly ConcurrentDictionary<Type, JsonElement> Schemas = new();

    public Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    ) => AskAsync<T>(capability, instructions, input, [], cancellationToken);

    public async Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        if (options.Provider == ModelProvider.None)
            return ModelOutcome<T>.Unavailable("no model provider is configured");
        if (client is null)
            return ModelOutcome<T>.Unavailable(
                $"the {options.Provider} provider is not set up (a key or region is missing)"
            );
        if (ExplainUnsentAttachment(options.Provider, attachments) is { } cannot)
            return ModelOutcome<T>.Unavailable(cannot);
        if (
            ModelRouting.Find(options, capability, options.Provider, out var problem)
            is not { } route
        )
            return ModelOutcome<T>.Unavailable(problem!);

        var schema = Schemas.GetOrAdd(typeof(T), type =>
            AIJsonUtilities.CreateJsonSchema(
                type,
                serializerOptions: Strict,
                inferenceOptions: SchemaOptions
            )
        );
        var chatOptions = new ChatOptions
        {
            ModelId = route.Model,
            MaxOutputTokens = options.MaxOutputTokens,
            ResponseFormat = ChatResponseFormat.ForJsonSchema(
                schema,
                BuildSchemaName(typeof(T)),
                $"The {typeof(T).Name} to answer with."
            ),
        };

        ChatResponse response;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.RequestTimeout);
        try
        {
            response = await client.GetResponseAsync(
                [
                    new ChatMessage(ChatRole.System, instructions),
                    new ChatMessage(ChatRole.User, BuildUserContents(input, attachments)),
                ],
                chatOptions,
                timeout.Token
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The {Provider} model provider did not answer a {Capability} call",
                options.Provider,
                capability
            );
            return ModelOutcome<T>.Unavailable(
                $"the {options.Provider} provider did not answer ({exception.GetType().Name})"
            );
        }

        var usage = new ModelUsage(
            route.Model,
            response.Usage?.InputTokenCount ?? 0,
            response.Usage?.OutputTokenCount ?? 0,
            route.Price
        );
        try
        {
            var value = JsonSerializer.Deserialize<T>(response.Text, Strict);
            return value is null
                ? ModelOutcome<T>.NonConforming("the answer was empty", usage)
                : ModelOutcome<T>.Answered(new ModelAnswer<T>(value, usage));
        }
        catch (JsonException exception)
        {
            return ModelOutcome<T>.NonConforming(TruncateMessage(exception.Message), usage);
        }
    }

    /// <summary>Returns why the provider cannot be sent these files, or null. PDFs never go to OpenAI-compatible services.</summary>
    private string? ExplainUnsentAttachment(
        ModelProvider provider,
        IReadOnlyList<ModelAttachment> attachments
    )
    {
        foreach (var attachment in attachments)
        {
            if (attachment.MediaType is not (Pdf or "image/jpeg" or "image/png"))
                return $"the {provider} provider is not sent {attachment.MediaType} files";
            if (attachment.MediaType == Pdf && provider == ModelProvider.OpenAICompatible)
                return "an OpenAI-compatible service is not sent PDF files";
        }

        return null;
    }

    private const string Pdf = "application/pdf";

    private static List<AIContent> BuildUserContents(
        string input,
        IReadOnlyList<ModelAttachment> attachments
    ) =>
        [
            .. attachments.Select(a => new DataContent(a.Content, a.MediaType)),
            new TextContent(input),
        ];

    private static string BuildSchemaName(Type type) =>
        new([.. type.Name.Where(char.IsAsciiLetterOrDigit)]);

    private static string TruncateMessage(string message) =>
        message.Length <= 300 ? message : message[..300];
}
