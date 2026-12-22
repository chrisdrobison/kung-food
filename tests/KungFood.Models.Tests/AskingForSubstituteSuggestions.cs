using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Repositories;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>The substitute suggestion and its route, asked through the host-built gateway.</summary>
public class AskingForSubstituteSuggestions
{
    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");

    private const string Answer =
        """{"suggestions":[{"line":1,"foods":["yogurt"],"sentence":"The sauce will be sharper."}]}""";

    private static Task<ModelOutcome<SubstituteSuggestionAnswer>> AskAsync(IModelGateway gateway) =>
        gateway.AskAsync<SubstituteSuggestionAnswer>(ModelCapability.SuggestSubstitutes, "i", "x");

    [Test]
    public async Task The_answer_is_asked_for_by_a_flat_schema_with_every_property_required_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(Answer);

        var outcome = await AskAsync(GatewayHost.CreateGateway(client, Bedrock));

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var suggestion = outcome.Answer!.Value.Suggestions.Single();
        await Assert.That(suggestion.Line).IsEqualTo(1);
        await Assert.That(suggestion.Foods).IsEquivalentTo(["yogurt"]);
        await Assert.That(suggestion.Sentence).IsEqualTo("The sauce will be sharper.");
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        var schema = format.Schema!.Value;
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["suggestions"]);
        await Assert
            .That(
                schema
                    .GetProperty("properties")
                    .GetProperty("suggestions")
                    .GetProperty("items")
                    .GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["line", "foods", "sentence"]);
    }

    [Test]
    public async Task An_answer_with_text_where_a_line_number_belongs_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(
            Answer.Replace("\"line\":1", "\"line\":\"one\"")
        );

        var outcome = await AskAsync(GatewayHost.CreateGateway(client, Bedrock));

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_job_has_a_built_in_route_at_the_same_small_model_and_price_as_the_import_jobs(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"suggestions":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(
            client,
            ("Models:Provider", provider),
            ("Models:Anthropic:ApiKey", "sk-stand-in")
        );

        var outcome = await AskAsync(gateway);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
    }
}
