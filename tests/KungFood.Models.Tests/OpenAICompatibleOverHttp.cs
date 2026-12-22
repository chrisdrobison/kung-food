using System.Text.Json;
using KungFood.DataSources.Models.OpenAI;
using KungFood.Domain.Models;
using KungFood.Repositories;
using KungFood.StandIns;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Models.Tests;

public class OpenAICompatibleOverHttp
{
    private const string Conforming =
        """{"title":"Pancakes","ingredients":["flour","eggs"],"servings":4,"course":"Main"}""";

    [Test]
    public async Task The_request_goes_to_the_configured_base_address_with_the_model_the_key_and_a_json_schema()
    {
        await using var server = await StandInChatCompletions.StartAsync(Conforming);
        var gateway = CreateGatewayFor(server, apiKey: "sk-stand-in");

        var outcome = await gateway.AskAsync<Dish>(
            ModelCapability.ExtractRecipe,
            "Read the recipe.",
            "Mix flour and eggs."
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Answer!.Value.Title).IsEqualTo("Pancakes");
        await Assert.That(outcome.Usage!.InputTokens).IsEqualTo(120);
        await Assert.That(outcome.Usage.OutputTokens).IsEqualTo(30);
        await Assert.That(outcome.Usage.Model).IsEqualTo("openrouter/some-model");
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.00018m);

        var request = server.Requests.Single();
        await Assert.That(request.Method).IsEqualTo("POST");
        await Assert.That(request.Path).IsEqualTo("/api/v1/chat/completions");
        await Assert.That(request.Authorization).IsEqualTo("Bearer sk-stand-in");
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        await Assert.That(root.GetProperty("model").GetString()).IsEqualTo("openrouter/some-model");
        var format = root.GetProperty("response_format");
        await Assert.That(format.GetProperty("type").GetString()).IsEqualTo("json_schema");
        var schema = format.GetProperty("json_schema");
        await Assert.That(schema.GetProperty("name").GetString()).IsEqualTo("Dish");
        await Assert
            .That(
                schema
                    .GetProperty("schema")
                    .GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["title", "ingredients", "servings", "course"]);
        var messages = root.GetProperty("messages").EnumerateArray().ToList();
        await Assert
            .That(messages.Select(m => m.GetProperty("role").GetString()!))
            .IsEquivalentTo(["system", "user"]);
    }

    [Test]
    public async Task A_service_that_needs_no_key_is_called_with_a_placeholder_one()
    {
        await using var server = await StandInChatCompletions.StartAsync(Conforming);
        var gateway = CreateGatewayFor(server, apiKey: null);

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(server.Requests.Single().Authorization).StartsWith("Bearer ");
    }

    [Test]
    public async Task A_non_conforming_answer_over_the_wire_is_an_error_with_its_tokens_counted()
    {
        await using var server = await StandInChatCompletions.StartAsync(
            """{"title":"Pancakes"}""",
            promptTokens: 1_000_000,
            completionTokens: 0
        );
        var gateway = CreateGatewayFor(server, apiKey: "k");

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
        await Assert.That(outcome.Usage!.CostUsd).IsEqualTo(1m);
    }

    [Test]
    public async Task A_server_error_means_the_model_is_unavailable_and_the_call_is_made_only_once()
    {
        await using var server = await StandInChatCompletions.StartAsync("", status: 500);
        var gateway = CreateGatewayFor(server, apiKey: "k");

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(server.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_refused_key_means_the_model_is_unavailable()
    {
        await using var server = await StandInChatCompletions.StartAsync("", status: 401);
        var gateway = CreateGatewayFor(server, apiKey: "wrong");

        var outcome = await gateway.AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Usage).IsNull();
    }

    [Test]
    public async Task A_base_address_that_is_not_a_web_address_leaves_the_provider_not_set_up()
    {
        using var host = GatewayHost.Build(
            builder => builder.AddKungFoodOpenAICompatibleModels(),
            ("Models:Provider", "OpenAICompatible"),
            ("Models:OpenAICompatible:BaseAddress", "not an address")
        );

        var outcome = await host
            .Services.GetRequiredService<IModelGateway>()
            .AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("not set up");
    }

    private static IModelGateway CreateGatewayFor(StandInChatCompletions server, string? apiKey)
    {
        List<(string, string)> settings =
        [
            ("Models:Provider", "OpenAICompatible"),
            ("Models:OpenAICompatible:BaseAddress", new Uri(server.Address, "/api/v1").ToString()),
            ("Models:Routing:ExtractRecipe:OpenAICompatible:Model", "openrouter/some-model"),
            ("Models:Routing:ExtractRecipe:OpenAICompatible:InputPerMillionUsd", "1"),
            ("Models:Routing:ExtractRecipe:OpenAICompatible:OutputPerMillionUsd", "2"),
        ];
        if (apiKey is not null)
            settings.Add(("Models:OpenAICompatible:ApiKey", apiKey));
        return GatewayHost
            .Build(builder => builder.AddKungFoodOpenAICompatibleModels(), [.. settings])
            .Services.GetRequiredService<IModelGateway>();
    }
}
