using KungFood.Domain.Models;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

public class AskingTheGateway
{
    private const string Conforming =
        """{"title":"Pancakes","ingredients":["flour","eggs"],"servings":4,"course":"Main"}""";

    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");

    [Test]
    public async Task A_conforming_answer_comes_back_typed_with_tokens_model_and_price()
    {
        var client = ScriptedChatClient.CreateReplying(
            Conforming,
            inputTokens: 1_234,
            outputTokens: 567
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<Dish>(
            ModelCapability.ExtractRecipe,
            "Read the recipe.",
            "Mix flour and eggs."
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var answer = outcome.Answer!;
        await Assert.That(answer.Value.Title).IsEqualTo("Pancakes");
        await Assert.That(answer.Value.Ingredients).IsEquivalentTo(["flour", "eggs"]);
        await Assert.That(answer.Value.Servings).IsEqualTo(4);
        await Assert.That(answer.Value.Course).IsEqualTo(Course.Main);
        await Assert.That(answer.Usage.Model).IsEqualTo("global.anthropic.claude-haiku-5-5");
        await Assert.That(answer.Usage.InputTokens).IsEqualTo(1_234);
        await Assert.That(answer.Usage.OutputTokens).IsEqualTo(567);
        await Assert.That(answer.Usage.CostUsd).IsEqualTo(0.0004069m);
    }

    [Test]
    public async Task The_request_names_the_routed_model_and_asks_for_the_schema_of_the_type()
    {
        var client = ScriptedChatClient.CreateReplying(Conforming);
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        await gateway.AskAsync<Dish>(
            ModelCapability.ExtractRecipe,
            "Read the recipe.",
            "The page."
        );

        var (messages, options) = client.Requests.Single();
        await Assert
            .That(messages.Select(m => m.Role))
            .IsEquivalentTo([ChatRole.System, ChatRole.User]);
        await Assert.That(messages[0].Text).IsEqualTo("Read the recipe.");
        await Assert.That(messages[1].Text).IsEqualTo("The page.");
        await Assert.That(options!.ModelId).IsEqualTo("global.anthropic.claude-haiku-5-5");
        await Assert.That(options.MaxOutputTokens).IsEqualTo(4096);
        var format = (ChatResponseFormatJson)options.ResponseFormat!;
        var schema = format.Schema!.Value;
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["title", "ingredients", "servings", "course"]);
        await Assert.That(schema.GetProperty("additionalProperties").GetBoolean()).IsFalse();
    }

    [Test]
    [Arguments(
        """{"ingredients":["flour"],"servings":null,"course":"Main"}""",
        "a missing property"
    )]
    [Arguments(
        """{"title":"P","ingredients":[],"servings":null,"course":"Main","extra":1}""",
        "an extra property"
    )]
    [Arguments(
        """{"title":"P","ingredients":"flour","servings":null,"course":"Main"}""",
        "the wrong type"
    )]
    [Arguments(
        """{"title":null,"ingredients":[],"servings":null,"course":"Main"}""",
        "a null that is not allowed"
    )]
    [Arguments(
        """{"title":"P","ingredients":[],"servings":null,"course":"Dessert"}""",
        "a value outside the enum"
    )]
    [Arguments("Here is your recipe: Pancakes", "text that is not JSON")]
    [Arguments("", "an empty answer")]
    [Arguments("null", "a JSON null")]
    public async Task An_answer_that_does_not_fit_the_schema_is_non_conforming_never_data_but_its_tokens_count(
        string answer,
        string because
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            answer,
            inputTokens: 1_000_000,
            outputTokens: 0
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming).Because(because);
        await Assert.That(outcome.Answer).IsNull();
        await Assert.That(outcome.Reason).IsNotEmpty();
        await Assert.That(outcome.Usage!.CostUsd).IsEqualTo(0.10m);
        await Assert.That(client.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_provider_that_fails_means_the_model_is_unavailable_with_nothing_used_and_no_retry()
    {
        var client = ScriptedChatClient.CreateThrowing(
            new HttpRequestException("no route to host")
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Usage).IsNull();
        await Assert.That(outcome.Reason).Contains("Bedrock");
        await Assert.That(outcome.Reason).DoesNotContain("no route to host");
        await Assert.That(client.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_provider_that_cannot_authenticate_is_unavailable_and_not_an_exception()
    {
        var client = ScriptedChatClient.CreateThrowing(
            new InvalidOperationException("Unable to find credentials")
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
    }

    [Test]
    public async Task A_provider_that_is_too_slow_is_unavailable()
    {
        var client = new ScriptedChatClient(async cancellation =>
        {
            await Task.Delay(TimeSpan.FromMinutes(1), cancellation);
            throw new InvalidOperationException("unreachable");
        });
        var gateway = GatewayHost.CreateGateway(
            client,
            Bedrock,
            ("Models:RequestTimeout", "00:00:00.100")
        );

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
    }

    [Test]
    public async Task The_callers_own_cancellation_is_not_an_unavailable_model()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var client = new ScriptedChatClient(async cancellation =>
        {
            await Task.Delay(TimeSpan.FromMinutes(1), cancellation);
            throw new InvalidOperationException("unreachable");
        });
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        await Assert
            .That(async () =>
                await gateway.AskAsync<Dish>(
                    ModelCapability.ExtractRecipe,
                    "i",
                    "x",
                    cancelled.Token
                )
            )
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task With_no_provider_configured_the_model_is_unavailable_and_no_client_is_called()
    {
        var client = ScriptedChatClient.CreateReplying(Conforming);
        var gateway = GatewayHost.CreateGateway(client);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("no model provider");
        await Assert.That(client.Requests).IsEmpty();
    }

    [Test]
    public async Task A_provider_named_but_not_set_up_has_no_client_and_is_unavailable()
    {
        var gateway = GatewayHost.CreateGateway(null, ("Models:Provider", "Anthropic"));

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("not set up");
    }

    [Test]
    public async Task A_provider_with_no_route_for_the_capability_is_unavailable()
    {
        var client = ScriptedChatClient.CreateReplying(Conforming);
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "OpenAI"));

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("no model is routed");
        await Assert.That(client.Requests).IsEmpty();
    }

    [Test]
    public async Task A_configured_route_replaces_the_built_in_one_and_prices_the_call()
    {
        var client = ScriptedChatClient.CreateReplying(
            Conforming,
            inputTokens: 2_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(
            client,
            Bedrock,
            ("Models:Routing:ExtractRecipe:Bedrock:Model", "a-bigger-model"),
            ("Models:Routing:ExtractRecipe:Bedrock:InputPerMillionUsd", "3"),
            ("Models:Routing:ExtractRecipe:Bedrock:OutputPerMillionUsd", "15.5")
        );

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo("a-bigger-model");
        await Assert.That(outcome.Usage!.Model).IsEqualTo("a-bigger-model");
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(21.5m);
    }

    [Test]
    public async Task A_route_with_no_price_is_not_used_so_a_call_can_never_be_free_by_mistake()
    {
        var client = ScriptedChatClient.CreateReplying(Conforming);
        var gateway = GatewayHost.CreateGateway(
            client,
            Bedrock,
            ("Models:Routing:ExtractRecipe:Bedrock:Model", "a-bigger-model")
        );

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("prices");
        await Assert.That(client.Requests).IsEmpty();
    }

    [Test]
    public async Task A_response_with_no_usage_counts_as_no_tokens()
    {
        var client = new ScriptedChatClient(_ =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Conforming)))
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.InputTokens).IsEqualTo(0);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0m);
    }

    [Test]
    public async Task The_cap_defaults_to_one_dollar_and_is_read_from_settings()
    {
        using var defaulted = GatewayHost.Build();
        using var configured = GatewayHost.Build(null, ("Models:MonthlyCapUsd", "2.50"));

        await Assert
            .That(defaulted.Services.GetService(typeof(ModelBudget)))
            .IsEqualTo(new ModelBudget(1.00m));
        await Assert
            .That(configured.Services.GetService(typeof(ModelBudget)))
            .IsEqualTo(new ModelBudget(2.50m));
    }
}
