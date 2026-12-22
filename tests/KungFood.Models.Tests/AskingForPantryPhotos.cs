using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Repositories;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>The pantry photo job asked through the host-built gateway.</summary>
public class AskingForPantryPhotos
{
    private static readonly (string, string) Bedrock = ("Models:Provider", "Bedrock");
    private static readonly (string, string) Key = ("Models:Anthropic:ApiKey", "sk-stand-in");

    private const string Answer = """{"items":[{"name":"green peas"},{"name":"flour"}]}""";

    private static readonly IReadOnlyList<ModelAttachment> Photos =
    [
        new([1, 2, 3], "image/jpeg"),
        new([4, 5], "image/jpeg"),
    ];

    private static Task<ModelOutcome<PantryPhotoAnswer>> AskAsync(
        IModelGateway gateway,
        IReadOnlyList<ModelAttachment>? photos = null
    ) =>
        gateway.AskAsync<PantryPhotoAnswer>(
            ModelCapability.ReadPantryPhoto,
            "i",
            "x",
            photos ?? Photos
        );

    [Test]
    public async Task The_photos_are_sent_in_order_and_the_answer_is_asked_for_by_a_flat_schema_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying(Answer);

        var outcome = await AskAsync(GatewayHost.CreateGateway(client, Bedrock));

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert
            .That(outcome.Answer!.Value.Items.Select(i => i.Name))
            .IsEquivalentTo(["green peas", "flour"]);
        var request = client.Requests.Single();
        var sent = request.Messages.SelectMany(m => m.Contents).OfType<DataContent>().ToList();
        await Assert
            .That(sent.Select(s => s.MediaType))
            .IsEquivalentTo(["image/jpeg", "image/jpeg"]);
        await Assert.That(sent[0].Data.ToArray()).IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert.That(sent[1].Data.ToArray()).IsEquivalentTo(new byte[] { 4, 5 });
        var format = (ChatResponseFormatJson)request.Options!.ResponseFormat!;
        var schema = format.Schema!.Value;
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["items"]);
        var item = schema.GetProperty("properties").GetProperty("items").GetProperty("items");
        await Assert
            .That(item.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["name"]);
        await Assert.That(item.GetProperty("properties").EnumerateObject().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task An_answer_with_a_number_where_text_belongs_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying("""{"items":[{"name":3}]}""");

        var outcome = await AskAsync(GatewayHost.CreateGateway(client, Bedrock));

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    public async Task An_item_with_a_property_the_schema_does_not_have_is_not_in_the_schema()
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"items":[{"name":"flour","count":2}]}"""
        );

        var outcome = await AskAsync(GatewayHost.CreateGateway(client, Bedrock));

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
    }

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_photo_job_has_a_built_in_route_at_the_same_small_model_and_price_as_the_picture_import(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"items":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );

        var outcome = await AskAsync(
            GatewayHost.CreateGateway(client, ("Models:Provider", provider), Key)
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo(model);
    }

    [Test]
    public async Task With_no_route_on_a_provider_the_photo_job_is_unavailable_and_sends_nothing()
    {
        var client = ScriptedChatClient.CreateReplying("""{"items":[]}""");

        var outcome = await AskAsync(
            GatewayHost.CreateGateway(
                client,
                ("Models:Provider", "OpenAI"),
                ("Models:OpenAI:ApiKey", "sk-stand-in")
            )
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(client.Requests).IsEmpty();
    }
}
