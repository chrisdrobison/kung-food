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

    public async Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    )
    {
        if (options.Provider == ModelProvider.None)
            return ModelOutcome<T>.Unavailable("no model provider is configured");
        if (client is null)
            return ModelOutcome<T>.Unavailable(
                $"the {options.Provider} provider is not set up (a key or region is missing)"
            );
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
                SchemaName(typeof(T)),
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
                    new ChatMessage(ChatRole.User, input),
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
            return ModelOutcome<T>.NonConforming(Brief(exception.Message), usage);
        }
    }

    private static string SchemaName(Type type) =>
        new([.. type.Name.Where(char.IsAsciiLetterOrDigit)]);

    private static string Brief(string message) => message.Length <= 300 ? message : message[..300];
}
