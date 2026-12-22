using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>An import's two typed answers, asked through the host-built gateway.</summary>
public class AskingForTheImportJobs
{
    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");
    private static readonly (string, string) Key = ("Models:Anthropic:ApiKey", "sk-stand-in");

    [Test]
    public async Task The_page_text_answer_is_asked_for_by_its_schema_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"title":"Flatbread","ingredients":[{"heading":"Dough","lines":["2 cups flour"]}],"steps":null}"""
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<ModelRecipeAnswer>(
            ModelCapability.ExtractRecipe,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Answer!.Value.Title).IsEqualTo("Flatbread");
        var group = outcome.Answer.Value.Ingredients!.Single();
        await Assert.That(group.Heading).IsEqualTo("Dough");
        await Assert.That(group.Lines!).IsEquivalentTo(["2 cups flour"]);
        await Assert.That(outcome.Answer.Value.Steps).IsNull();
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        await Assert
            .That(
                format
                    .Schema!.Value.GetProperty("required")
                    .EnumerateArray()
                    .Select(e => e.GetString()!)
            )
            .IsEquivalentTo(["title", "ingredients", "steps"]);
    }

    [Test]
    public async Task The_line_answer_is_asked_for_by_its_schema_with_every_property_required_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"lines":[{"index":1,"amount":"2","amountTo":null,"unit":"cups","food":"flour","note":null}]}"""
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<IngredientLinesAnswer>(
            ModelCapability.ReadIngredientLines,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        var line = outcome.Answer!.Value.Lines!.Single();
        await Assert.That(line.Index).IsEqualTo(1);
        await Assert.That(line.Amount).IsEqualTo("2");
        await Assert.That(line.AmountTo).IsNull();
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        var item = format
            .Schema!.Value.GetProperty("properties")
            .GetProperty("lines")
            .GetProperty("items");
        await Assert
            .That(item.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["index", "amount", "amountTo", "unit", "food", "note"]);
    }

    [Test]
    public async Task A_line_answer_with_a_number_where_text_belongs_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"lines":[{"index":1,"amount":2,"amountTo":null,"unit":null,"food":"flour","note":null}]}"""
        );
        var gateway = GatewayHost.CreateGateway(client, Bedrock);

        var outcome = await gateway.AskAsync<IngredientLinesAnswer>(
            ModelCapability.ReadIngredientLines,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_line_job_has_a_built_in_route_at_the_same_small_model_and_price_as_the_page_text_job(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"lines":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", provider), Key);

        var outcome = await gateway.AskAsync<IngredientLinesAnswer>(
            ModelCapability.ReadIngredientLines,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo(model);
    }

    [Test]
    public async Task With_no_route_on_a_provider_the_line_job_is_unavailable_and_sends_nothing()
    {
        var client = ScriptedChatClient.CreateReplying("""{"lines":[]}""");
        var gateway = GatewayHost.CreateGateway(
            client,
            ("Models:Provider", "OpenAI"),
            ("Models:OpenAI:ApiKey", "sk-stand-in")
        );

        var outcome = await gateway.AskAsync<IngredientLinesAnswer>(
            ModelCapability.ReadIngredientLines,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(client.Requests).IsEmpty();
    }
}
