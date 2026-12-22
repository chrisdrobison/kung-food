using KungFood.Domain.Models;
using KungFood.Domain.Planning;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>The wishes job asked through the host-built gateway.</summary>
public class AskingForTheWeekWishes
{
    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");
    private static readonly (string, string) Key = ("Models:Anthropic:ApiKey", "sk-stand-in");

    private const string Answer =
        """{"items":[{"kind":"nights","source":"a soup night","tag":"Soup","group":null,"meatless":null,"min":1,"max":null,"day":null,"food":null,"minutes":null}],"notUnderstood":["cheap"]}""";

    [Test]
    public async Task The_answer_is_asked_for_by_a_flat_schema_with_every_property_required_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(Answer);
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<WeekWishesAnswer>(
            ModelCapability.ReadWeekWishes,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var item = outcome.Answer!.Value.Items.Single();
        await Assert.That(item.Kind).IsEqualTo("nights");
        await Assert.That(item.Tag).IsEqualTo("Soup");
        await Assert.That(item.Min).IsEqualTo(1);
        await Assert.That(item.Max).IsNull();
        await Assert.That(outcome.Answer.Value.NotUnderstood).IsEquivalentTo(["cheap"]);
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        var properties = format.Schema!.Value.GetProperty("properties");
        await Assert
            .That(
                format
                    .Schema!.Value.GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["items", "notUnderstood"]);
        await Assert
            .That(
                properties
                    .GetProperty("items")
                    .GetProperty("items")
                    .GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo([
                "kind",
                "source",
                "tag",
                "group",
                "meatless",
                "min",
                "max",
                "day",
                "food",
                "minutes",
            ]);
    }

    [Test]
    public async Task An_answer_with_a_number_where_text_belongs_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(
            Answer.Replace("\"tag\":\"Soup\"", "\"tag\":3")
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<WeekWishesAnswer>(
            ModelCapability.ReadWeekWishes,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    public async Task An_answer_that_leaves_a_property_out_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(
            Answer.Replace("\"minutes\":null", "\"unit\":null")
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<WeekWishesAnswer>(
            ModelCapability.ReadWeekWishes,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_wishes_job_has_a_built_in_route_at_the_same_small_model_and_price_as_the_import_jobs(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"items":[],"notUnderstood":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", provider), Key);

        var outcome = await gateway.AskAsync<WeekWishesAnswer>(
            ModelCapability.ReadWeekWishes,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo(model);
    }

    [Test]
    public async Task With_no_route_on_a_provider_the_wishes_job_is_unavailable_and_sends_nothing()
    {
        var client = ScriptedChatClient.CreateReplying("""{"items":[],"notUnderstood":[]}""");
        var gateway = GatewayHost.CreateGateway(
            client,
            ("Models:Provider", "OpenAI"),
            ("Models:OpenAI:ApiKey", "sk-stand-in")
        );

        var outcome = await gateway.AskAsync<WeekWishesAnswer>(
            ModelCapability.ReadWeekWishes,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(client.Requests).IsEmpty();
    }
}
