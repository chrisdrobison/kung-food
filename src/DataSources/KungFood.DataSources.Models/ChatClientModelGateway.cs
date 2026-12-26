using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Models;

/// <summary>
/// The one <see cref="IModelGateway"/>, over whichever <see cref="IChatClient"/> the host registered, or one built for a household's
/// own key. A failure to reach or authenticate with the provider is "unavailable"; an answer that does not
/// deserialize strictly into the requested type is "non-conforming". It makes one call and never retries.
/// </summary>
internal sealed class ChatClientModelGateway(
    ModelsOptions options,
    IChatClient? client,
    IServiceProvider services,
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

        ChatResponse response;
        try
        {
            response = await RequestAsync<T>(
                client,
                route.Model,
                instructions,
                input,
                attachments,
                cancellationToken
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

        return ReadAnswer<T>(response, route, exception => TruncateMessage(exception.Message));
    }

    public async Task<ModelOutcome<T>> AskWithHouseholdKeyAsync<T>(
        HouseholdModelKey key,
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        var provider = Enum.Parse<ModelProvider>(key.Provider.ToString());
        if (ExplainUnsentAttachment(provider, attachments) is { } cannot)
            return ModelOutcome<T>.Unavailable(cannot);
        // A model the household names has no price this server knows; the operator's routes are for the server's key only.
        var found = key.Model is { } named
            ? (named, new ModelPrice(0, 0))
            : ModelRouting.FindBuiltIn(capability, provider);
        if (found is not { } route)
            return ModelOutcome<T>.Unavailable(
                $"no model is routed for {capability} on {provider}"
            );

        ChatResponse response;
        try
        {
            using var own = services.GetRequiredKeyedService<Func<HouseholdModelKey, IChatClient>>(
                key.Provider
            )(key);
            response = await RequestAsync<T>(
                own,
                route.Model,
                instructions,
                input,
                attachments,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Never the exception or its message: a service can repeat the key in its error.
            logger.LogWarning(
                "A {Capability} call with a household's own {Provider} key failed ({Failure})",
                capability,
                key.Provider,
                exception.GetType().Name
            );
            var classify = services.GetKeyedService<Func<Exception, HouseholdModelKeyFault?>>(
                key.Provider
            );
            return classify?.Invoke(exception) is { } fault
                ? ModelOutcome<T>.KeyNotUsable(fault)
                : ModelOutcome<T>.Unavailable(
                    $"the household's {provider} provider did not answer ({exception.GetType().Name})"
                );
        }

        return ReadAnswer<T>(response, route, _ => "the answer did not fit its schema");
    }

    /// <summary>Makes the one call, asking for an answer in the schema of <typeparamref name="T"/>.</summary>
    private async Task<ChatResponse> RequestAsync<T>(
        IChatClient chat,
        string model,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken
    )
    {
        var schema = Schemas.GetOrAdd(typeof(T), type =>
            AIJsonUtilities.CreateJsonSchema(
                type,
                serializerOptions: Strict,
                inferenceOptions: SchemaOptions
            )
        );
        var chatOptions = new ChatOptions
        {
            ModelId = model,
            MaxOutputTokens = options.MaxOutputTokens,
            ResponseFormat = ChatResponseFormat.ForJsonSchema(
                schema,
                BuildSchemaName(typeof(T)),
                $"The {typeof(T).Name} to answer with."
            ),
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.RequestTimeout);
        return await chat.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, instructions),
                new ChatMessage(ChatRole.User, BuildUserContents(input, attachments)),
            ],
            chatOptions,
            timeout.Token
        );
    }

    private static ModelOutcome<T> ReadAnswer<T>(
        ChatResponse response,
        (string Model, ModelPrice Price) route,
        Func<JsonException, string> explainMisfit
    )
    {
        var usage = new ModelUsage(
            route.Model,
            Math.Max(0, response.Usage?.InputTokenCount ?? 0),
            Math.Max(0, response.Usage?.OutputTokenCount ?? 0),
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
            return ModelOutcome<T>.NonConforming(explainMisfit(exception), usage);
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
