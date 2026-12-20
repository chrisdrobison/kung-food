using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Repositories;

namespace KungFood.Models.Tests;

// The receipt job's built-in routes, through the gateway as the host builds it. The answer is the pantry photo answer, covered in AskingForPantryPhotos.
public class AskingForReceipts
{
    private static readonly (string, string) Key = ("Models:Anthropic:ApiKey", "sk-stand-in");

    private static Task<ModelOutcome<PantryPhotoAnswer>> AskAsync(IModelGateway gateway) =>
        gateway.AskAsync<PantryPhotoAnswer>(
            ModelCapability.ReadReceipt,
            "i",
            "x",
            [new ModelAttachment([1, 2, 3], "image/jpeg")]
        );

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_receipt_job_has_a_built_in_route_at_the_same_small_model_and_price_as_the_shelf_photo(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.Replying(
            """{"items":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );

        var outcome = await AskAsync(
            GatewayHost.Gateway(client, ("Models:Provider", provider), Key)
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
        await Assert.That(client.Requests.Single().Options!.ModelId).IsEqualTo(model);
    }
}
