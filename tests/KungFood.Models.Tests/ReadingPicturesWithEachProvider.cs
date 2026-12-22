using System.Text.Json;
using Amazon.Runtime;
using KungFood.DataSources.Models.Anthropic;
using KungFood.DataSources.Models.Bedrock;
using KungFood.DataSources.Models.OpenAI;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Repositories;
using KungFood.StandIns;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Models.Tests;

/// <summary>What each provider's client sends for a file or picture, and how its answer is read.</summary>
public class ReadingPicturesWithEachProvider
{
    private const string Answer =
        """{\"title\":\"Soup\",\"ingredients\":[{\"heading\":null,\"lines\":[\"1 onion\"]}],\"steps\":null}""";

    private static readonly byte[] PdfBytes = [1, 2, 3];
    private static readonly byte[] JpegBytes = [4, 5];
    private const string PdfBase64 = "AQID";
    private const string JpegBase64 = "BAU=";

    private static readonly IReadOnlyList<ModelAttachment> PdfAndPhoto =
    [
        new ModelAttachment(PdfBytes, "application/pdf"),
        new ModelAttachment(JpegBytes, "image/jpeg"),
    ];

    private static readonly IReadOnlyList<ModelAttachment> PhotoOnly =
    [
        new ModelAttachment(JpegBytes, "image/jpeg"),
        new ModelAttachment([6], "image/png"),
    ];

    private static string AnthropicReply =>
        $$$"""{"id":"msg_1","type":"message","role":"assistant","model":"claude-haiku-5-5","content":[{"type":"text","text":"{{{Answer}}}"}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":1000000,"output_tokens":0}}""";

    // Bedrock answers a typed request as a call of the tool the adapter offers.
    private const string BedrockReply =
        """{"output":{"message":{"role":"assistant","content":[{"toolUse":{"toolUseId":"t1","name":"generate_response","input":{"title":"Soup","ingredients":[{"heading":null,"lines":["1 onion"]}],"steps":null}}}]}},"stopReason":"tool_use","usage":{"inputTokens":1000000,"outputTokens":0,"totalTokens":1000000},"metrics":{"latencyMs":1}}""";

    private static Task<ModelOutcome<ModelRecipeAnswer>> AskAsync(
        IModelGateway gateway,
        IReadOnlyList<ModelAttachment> attachments
    ) =>
        gateway.AskAsync<ModelRecipeAnswer>(
            ModelCapability.ReadRecipeFromImage,
            "Read the recipe.",
            "The attached pages are one recipe.",
            attachments
        );

    private static async Task AssertReadAsync(ModelOutcome<ModelRecipeAnswer> outcome, string model)
    {
        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Answer!.Value.Title).IsEqualTo("Soup");
        await Assert
            .That(outcome.Answer.Value.Ingredients!.Single().Lines!)
            .IsEquivalentTo(["1 onion"]);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.InputTokens).IsEqualTo(1_000_000);
    }

    [Test]
    public async Task Anthropic_gets_a_pdf_as_a_document_block_and_a_photo_as_an_image_block_before_the_text()
    {
        await using var server = await StandInModelApi.StartAsync(AnthropicReply);
        var client = AnthropicModelsServices.Create(
            "sk-stand-in",
            server.Address.ToString().TrimEnd('/')
        );
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "Anthropic"));

        var outcome = await AskAsync(gateway, PdfAndPhoto);

        await AssertReadAsync(outcome, "claude-haiku-5-5");
        await Assert.That(outcome.Usage!.CostUsd).IsEqualTo(0.10m);
        var request = server.Requests.Single();
        await Assert.That(request.Path).IsEqualTo("/v1/messages");
        using var body = JsonDocument.Parse(request.Body);
        var content = body
            .RootElement.GetProperty("messages")[0]
            .GetProperty("content")
            .EnumerateArray()
            .ToList();
        await Assert.That(content.Count).IsEqualTo(3);
        await Assert.That(content[0].GetProperty("type").GetString()).IsEqualTo("document");
        var pdf = content[0].GetProperty("source");
        await Assert.That(pdf.GetProperty("type").GetString()).IsEqualTo("base64");
        await Assert.That(pdf.GetProperty("media_type").GetString()).IsEqualTo("application/pdf");
        await Assert.That(pdf.GetProperty("data").GetString()).IsEqualTo(PdfBase64);
        await Assert.That(content[1].GetProperty("type").GetString()).IsEqualTo("image");
        var image = content[1].GetProperty("source");
        await Assert.That(image.GetProperty("type").GetString()).IsEqualTo("base64");
        await Assert.That(image.GetProperty("media_type").GetString()).IsEqualTo("image/jpeg");
        await Assert.That(image.GetProperty("data").GetString()).IsEqualTo(JpegBase64);
        await Assert.That(content[2].GetProperty("type").GetString()).IsEqualTo("text");
        await Assert
            .That(body.RootElement.GetProperty("model").GetString())
            .IsEqualTo("claude-haiku-5-5");
    }

    [Test]
    public async Task Bedrock_gets_a_pdf_as_a_document_with_format_pdf_and_a_photo_as_an_image_with_format_jpeg()
    {
        await using var server = await StandInModelApi.StartAsync(BedrockReply);
        var client = BedrockModelsServices.CreateAt(
            server.Address,
            new BasicAWSCredentials("stand-in", "stand-in")
        );
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "Bedrock"));

        var outcome = await AskAsync(gateway, PdfAndPhoto);

        await AssertReadAsync(outcome, "global.anthropic.claude-haiku-5-5");
        var request = server.Requests.Single();
        await Assert
            .That(request.Path)
            .IsEqualTo("/model/global.anthropic.claude-haiku-5-5/converse");
        using var body = JsonDocument.Parse(request.Body);
        var content = body
            .RootElement.GetProperty("messages")[0]
            .GetProperty("content")
            .EnumerateArray()
            .ToList();
        await Assert.That(content.Count).IsEqualTo(3);
        var document = content[0].GetProperty("document");
        await Assert.That(document.GetProperty("format").GetString()).IsEqualTo("pdf");
        await Assert.That(document.GetProperty("name").GetString()).IsNotEmpty();
        await Assert
            .That(document.GetProperty("source").GetProperty("bytes").GetString())
            .IsEqualTo(PdfBase64);
        var image = content[1].GetProperty("image");
        await Assert.That(image.GetProperty("format").GetString()).IsEqualTo("jpeg");
        await Assert
            .That(image.GetProperty("source").GetProperty("bytes").GetString())
            .IsEqualTo(JpegBase64);
        await Assert.That(content[2].GetProperty("text").GetString()).IsNotEmpty();
    }

    [Test]
    public async Task OpenAI_gets_a_pdf_as_a_file_part_with_a_data_address_and_a_photo_as_an_image_url()
    {
        await using var server = await StandInChatCompletions.StartAsync(
            Answer.Replace("\\\"", "\"")
        );
        var gateway = OpenAIGateway(server, "OpenAI");

        var outcome = await AskAsync(gateway, PdfAndPhoto);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo("a-vision-model");
        var request = server.Requests.Single();
        using var body = JsonDocument.Parse(request.Body);
        var content = body
            .RootElement.GetProperty("messages")
            .EnumerateArray()
            .Single(m => m.GetProperty("role").GetString() == "user")
            .GetProperty("content")
            .EnumerateArray()
            .ToList();
        await Assert.That(content.Count).IsEqualTo(3);
        await Assert.That(content[0].GetProperty("type").GetString()).IsEqualTo("file");
        var file = content[0].GetProperty("file");
        await Assert
            .That(file.GetProperty("file_data").GetString())
            .IsEqualTo($"data:application/pdf;base64,{PdfBase64}");
        await Assert.That(file.GetProperty("filename").GetString()).EndsWith(".pdf");
        await Assert.That(content[1].GetProperty("type").GetString()).IsEqualTo("image_url");
        await Assert
            .That(content[1].GetProperty("image_url").GetProperty("url").GetString())
            .IsEqualTo($"data:image/jpeg;base64,{JpegBase64}");
        await Assert.That(content[2].GetProperty("type").GetString()).IsEqualTo("text");
    }

    [Test]
    public async Task An_openai_compatible_service_gets_photos_but_is_never_sent_a_pdf()
    {
        await using var server = await StandInChatCompletions.StartAsync(
            Answer.Replace("\\\"", "\"")
        );
        var gateway = OpenAIGateway(server, "OpenAICompatible");

        var photos = await AskAsync(gateway, PhotoOnly);
        var pdf = await AskAsync(gateway, PdfAndPhoto);

        await Assert.That(photos.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(pdf.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(pdf.Reason).Contains("PDF");
        await Assert.That(pdf.Usage).IsNull();
        await Assert.That(server.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_file_type_no_provider_is_sent_makes_the_model_unavailable_before_any_request()
    {
        await using var server = await StandInModelApi.StartAsync(AnthropicReply);
        var client = AnthropicModelsServices.Create(
            "sk-stand-in",
            server.Address.ToString().TrimEnd('/')
        );
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "Anthropic"));

        var outcome = await AskAsync(gateway, [new ModelAttachment([1], "image/heic")]);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task OpenAI_has_no_built_in_route_so_the_capability_is_unavailable_until_configured()
    {
        await using var server = await StandInChatCompletions.StartAsync("{}");
        var gateway = GatewayHost
            .Build(
                builder => builder.AddKungFoodOpenAIModels(),
                ("Models:Provider", "OpenAI"),
                ("Models:OpenAI:ApiKey", "sk-stand-in")
            )
            .Services.GetRequiredService<IModelGateway>();

        var outcome = await AskAsync(gateway, PhotoOnly);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert.That(outcome.Reason).Contains("ReadRecipeFromImage");
    }

    [Test]
    public async Task Bedrock_and_Anthropic_route_the_capability_to_the_small_model_by_default()
    {
        var bedrock = ScriptedChatClient.CreateReplying(Answer.Replace("\\\"", "\""));
        var anthropic = ScriptedChatClient.CreateReplying(Answer.Replace("\\\"", "\""));

        await AskAsync(
            GatewayHost.CreateGateway(bedrock, ("Models:Provider", "Bedrock")),
            PhotoOnly
        );
        await AskAsync(
            GatewayHost.CreateGateway(anthropic, ("Models:Provider", "Anthropic")),
            PhotoOnly
        );

        await Assert
            .That(bedrock.Requests.Single().Options!.ModelId)
            .IsEqualTo("global.anthropic.claude-haiku-5-5");
        await Assert
            .That(anthropic.Requests.Single().Options!.ModelId)
            .IsEqualTo("claude-haiku-5-5");
    }

    [Test]
    public async Task The_text_call_with_no_files_sends_one_text_part_as_before()
    {
        var client = ScriptedChatClient.CreateReplying(Answer.Replace("\\\"", "\""));
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "Bedrock"));

        await gateway.AskAsync<ModelRecipeAnswer>(ModelCapability.ExtractRecipe, "i", "page text");

        var user = client.Requests.Single().Messages.Single(m => m.Role.Value == "user");
        await Assert.That(user.Contents.Count).IsEqualTo(1);
    }

    private static IModelGateway OpenAIGateway(StandInChatCompletions server, string provider) =>
        GatewayHost.CreateGateway(
            OpenAIModelsServices.Create("sk-stand-in", new Uri(server.Address, "/v1")),
            ("Models:Provider", provider),
            ($"Models:Routing:ReadRecipeFromImage:{provider}:Model", "a-vision-model"),
            ($"Models:Routing:ReadRecipeFromImage:{provider}:InputPerMillionUsd", "1"),
            ($"Models:Routing:ReadRecipeFromImage:{provider}:OutputPerMillionUsd", "2")
        );
}
