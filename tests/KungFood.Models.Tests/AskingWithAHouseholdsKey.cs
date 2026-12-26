using Amazon.Runtime.Internal;
using KungFood.Domain.Models;
using KungFood.StandIns;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Models.Tests;

/// <summary>What a household's own key sends, to where, and what it costs.</summary>
public class AskingWithAHouseholdsKey
{
    private const string Key = HouseholdGatewayHost.Key;

    [Test]
    [Arguments(HouseholdModelProvider.Anthropic, "https://api.anthropic.com/v1/messages")]
    [Arguments(HouseholdModelProvider.OpenAI, "https://api.openai.com/v1/chat/completions")]
    [Arguments(
        HouseholdModelProvider.Bedrock,
        "https://bedrock-runtime.eu-west-1.amazonaws.com/model/global.anthropic.claude-haiku-5-5/converse"
    )]
    public async Task The_providers_own_host_is_asked_with_the_households_key_and_the_servers_client_is_not(
        HouseholdModelProvider provider,
        string address
    )
    {
        var network = new RecordingHandler(ProviderReplies.Build(provider));
        var server = ScriptedChatClient.CreateReplying(HouseholdGatewayHost.Answer);
        var gateway = HouseholdGatewayHost.Create(
            provider,
            network,
            server,
            settings: ("Models:Provider", "Anthropic")
        );
        var key = HouseholdGatewayHost.MakeKey(provider);

        var first = await gateway.AskDishAsync(key);
        var second = await gateway.AskDishAsync(key);

        await Assert.That(first.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(second.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(first.Answer!.Value.Title).IsEqualTo("Pancakes");
        await Assert.That(network.Requests.Count).IsEqualTo(2);
        foreach (var request in network.Requests)
        {
            await Assert.That(request.Address.AbsoluteUri).IsEqualTo(address);
            await Assert.That(request.Headers).Contains(Key);
        }

        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    [NotInParallel]
    [Arguments(HouseholdModelProvider.Anthropic, "api.anthropic.com")]
    [Arguments(HouseholdModelProvider.OpenAI, "api.openai.com")]
    [Arguments(HouseholdModelProvider.Bedrock, "bedrock-runtime.eu-west-1.amazonaws.com")]
    public async Task Nothing_the_servers_environment_names_reaches_a_households_call(
        HouseholdModelProvider provider,
        string host
    )
    {
        string[] names =
        [
            "ANTHROPIC_API_KEY",
            "ANTHROPIC_AUTH_TOKEN",
            "ANTHROPIC_BASE_URL",
            "OPENAI_API_KEY",
            "OPENAI_BASE_URL",
            "AWS_BEARER_TOKEN_BEDROCK",
            "AWS_ACCESS_KEY_ID",
            "AWS_SECRET_ACCESS_KEY",
            "AWS_ENDPOINT_URL",
            "AWS_ENDPOINT_URL_BEDROCK_RUNTIME",
        ];
        Dictionary<string, string> set = names.ToDictionary(
            n => n,
            _ => "https://operator.example.test"
        );
        set["AWS_USE_FIPS_ENDPOINT"] = "true";
        set["AWS_USE_DUALSTACK_ENDPOINT"] = "true";
        set["AWS_SDK_UA_APP_ID"] = "operator-app";
        var before = set.Keys.ToDictionary(n => n, Environment.GetEnvironmentVariable);
        var network = new RecordingHandler(ProviderReplies.Build(provider));
        try
        {
            foreach (var (name, value) in set)
                Environment.SetEnvironmentVariable(name, value);
            // The AWS SDK reads these once and keeps them.
            FallbackInternalConfigurationFactory.Reset();

            var outcome = await HouseholdGatewayHost
                .Create(provider, network)
                .AskDishAsync(HouseholdGatewayHost.MakeKey(provider));

            await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        }
        finally
        {
            foreach (var (name, value) in before)
                Environment.SetEnvironmentVariable(name, value);
            FallbackInternalConfigurationFactory.Reset();
        }

        var request = network.Requests.Single();
        await Assert.That(request.Address.Host).IsEqualTo(host);
        await Assert.That(request.Headers).Contains(Key);
        await Assert.That(request.Headers).DoesNotContain("operator");
    }

    [Test]
    [Arguments(HouseholdModelProvider.Anthropic)]
    [Arguments(HouseholdModelProvider.OpenAI)]
    [Arguments(HouseholdModelProvider.Bedrock)]
    public async Task A_negative_token_count_from_a_service_is_counted_as_none(
        HouseholdModelProvider provider
    )
    {
        var network = new RecordingHandler(ProviderReplies.Build(provider, tokens: -5));
        var gateway = HouseholdGatewayHost.Create(provider, network);

        var outcome = await gateway.AskDishAsync(HouseholdGatewayHost.MakeKey(provider));

        await Assert.That(outcome.Usage!.InputTokens).IsEqualTo(0);
        await Assert.That(outcome.Usage.OutputTokens).IsEqualTo(0);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0m);
    }

    [Test]
    [Arguments(HouseholdModelProvider.Anthropic)]
    [Arguments(HouseholdModelProvider.OpenAI)]
    [Arguments(HouseholdModelProvider.Bedrock)]
    public async Task The_client_a_provider_shares_does_not_follow_a_redirect(
        HouseholdModelProvider provider
    )
    {
        await using var service = await StandInChatCompletions.StartAsync(
            "",
            307,
            location: "/elsewhere"
        );
        var http = HouseholdGatewayHost
            .BuildServices()
            .GetRequiredKeyedService<HttpClient>(provider);

        using var answer = await http.GetAsync(service.Address);

        await Assert.That((int)answer.StatusCode).IsEqualTo(307);
        await Assert.That(service.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(HouseholdModelProvider.Anthropic)]
    [Arguments(HouseholdModelProvider.OpenAI)]
    [Arguments(HouseholdModelProvider.Bedrock)]
    public async Task The_client_a_provider_shares_carries_no_cookie_from_one_household_to_the_next(
        HouseholdModelProvider provider
    )
    {
        await using var service = await StandInChatCompletions.StartAsync(
            "",
            setCookie: "household=first"
        );
        var http = HouseholdGatewayHost
            .BuildServices()
            .GetRequiredKeyedService<HttpClient>(provider);

        using var first = await http.GetAsync(service.Address);
        using var second = await http.GetAsync(service.Address);

        await Assert.That(service.Requests.Select(r => r.Cookie)).IsEquivalentTo(["", ""]);
    }

    [Test]
    [Arguments(HouseholdModelProvider.Anthropic, "claude-haiku-5-5")]
    [Arguments(HouseholdModelProvider.Bedrock, "global.anthropic.claude-haiku-5-5")]
    public async Task Anthropic_and_Bedrock_use_the_built_in_route_whatever_the_operator_routes(
        HouseholdModelProvider provider,
        string model
    )
    {
        var gateway = HouseholdGatewayHost.Create(
            provider,
            new RecordingHandler(ProviderReplies.Build(provider)),
            settings:
            [
                ($"Models:Routing:ExtractRecipe:{provider}:Model", "operator-model"),
                ($"Models:Routing:ExtractRecipe:{provider}:InputPerMillionUsd", "50"),
                ($"Models:Routing:ExtractRecipe:{provider}:OutputPerMillionUsd", "50"),
            ]
        );

        var outcome = await gateway.AskDishAsync(HouseholdGatewayHost.MakeKey(provider));

        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
    }

    [Test]
    public async Task A_model_the_household_names_is_asked_for_and_costs_nothing()
    {
        var network = new RecordingHandler(ProviderReplies.Build(HouseholdModelProvider.OpenAI));
        var gateway = HouseholdGatewayHost.Create(HouseholdModelProvider.OpenAI, network);

        var outcome = await gateway.AskDishAsync(
            HouseholdGatewayHost.MakeKey(HouseholdModelProvider.OpenAI)
        );

        await Assert.That(outcome.Usage!.Model).IsEqualTo("household/model-1");
        await Assert.That(outcome.Usage.InputTokens).IsEqualTo(1_000_000);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0m);
        await Assert.That(network.Requests.Single().Body).Contains("household/model-1");
    }

    [Test]
    public async Task An_OpenAI_compatible_service_is_asked_at_its_address_with_the_households_key()
    {
        await using var service = await StandInChatCompletions.StartAsync(
            HouseholdGatewayHost.Answer,
            https: true
        );
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: new Uri(service.Address, "/api/v1").ToString()
        );

        var outcome = await HouseholdGatewayHost.Create().AskDishAsync(key);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var request = service.Requests.Single();
        await Assert.That(request.Path).IsEqualTo("/api/v1/chat/completions");
        await Assert.That(request.Authorization).IsEqualTo($"Bearer {Key}");
        await Assert.That(request.Body).Contains("household/model-1");
    }

    [Test]
    public async Task A_compatible_service_with_no_key_is_called_with_a_placeholder_one()
    {
        await using var service = await StandInChatCompletions.StartAsync(
            HouseholdGatewayHost.Answer,
            https: true
        );
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            key: null,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost.Create().AskDishAsync(key);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(service.Requests.Single().Authorization).IsEqualTo("Bearer not-needed");
    }

    [Test]
    public async Task A_households_key_works_on_a_server_with_no_provider()
    {
        var gateway = HouseholdGatewayHost.Create(
            network: new RecordingHandler(ProviderReplies.Build(HouseholdModelProvider.Anthropic)),
            settings: ("Models:Provider", "None")
        );

        var outcome = await gateway.AskDishAsync(
            HouseholdGatewayHost.MakeKey(HouseholdModelProvider.Anthropic)
        );

        await Assert.That(gateway.IsConfigured).IsFalse();
        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
    }

    [Test]
    public async Task A_compatible_service_is_never_sent_a_pdf()
    {
        await using var service = await StandInChatCompletions.StartAsync("{}", https: true);
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost
            .Create()
            .AskWithHouseholdKeyAsync<Dish>(
                key,
                ModelCapability.ReadRecipeFromImage,
                "i",
                "x",
                [new ModelAttachment([1], "application/pdf")]
            );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(service.Requests).IsEmpty();
    }
}
