using KungFood.Domain.Cookbooks;
using KungFood.Domain.Models;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>The section suggestion asked through the host-built gateway.</summary>
public class AskingForCookbookSections
{
    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");

    private const string Answer = """{"sections":[{"name":"Soups","recipes":[1,3]}]}""";

    [Test]
    public async Task The_answer_is_asked_for_by_a_flat_schema_with_every_property_required_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(Answer);
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<SectionSuggestionAnswer>(
            ModelCapability.SuggestCookbookSections,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var section = outcome.Answer!.Value.Sections.Single();
        await Assert.That(section.Name).IsEqualTo("Soups");
        await Assert.That(section.Recipes).IsEquivalentTo([1, 3]);
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        var schema = format.Schema!.Value;
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["sections"]);
        await Assert
            .That(
                schema
                    .GetProperty("properties")
                    .GetProperty("sections")
                    .GetProperty("items")
                    .GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["name", "recipes"]);
    }

    [Test]
    public async Task An_answer_with_text_where_a_recipe_number_belongs_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(Answer.Replace("[1,3]", "[\"first\"]"));
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<SectionSuggestionAnswer>(
            ModelCapability.SuggestCookbookSections,
            "i",
            "x"
        );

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
            """{"sections":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(
            client,
            ("Models:Provider", provider),
            ("Models:Anthropic:ApiKey", "sk-stand-in")
        );

        var outcome = await gateway.AskAsync<SectionSuggestionAnswer>(
            ModelCapability.SuggestCookbookSections,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo(model);
    }
}
