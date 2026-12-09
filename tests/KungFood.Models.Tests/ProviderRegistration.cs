using KungFood.DataSources.Models.Anthropic;
using KungFood.DataSources.Models.Bedrock;
using KungFood.DataSources.Models.OpenAI;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Models.Tests;

public class ProviderRegistration
{
    [Test]
    public async Task Bedrock_builds_nothing_and_reads_no_credentials_until_a_call_is_made()
    {
        using var host = GatewayHost.Build(
            builder => builder.AddKungFoodBedrockModels(),
            ("Models:Provider", "Bedrock"),
            ("Models:Bedrock:Region", "us-east-1")
        );

        var client = host.Services.GetRequiredService<IChatClient>();

        await Assert.That(client).IsTypeOf<DeferredChatClient>();
        await Assert.That(((DeferredChatClient)client).IsCreated).IsFalse();
    }

    [Test]
    public async Task A_failure_to_build_the_bedrock_client_is_thrown_by_the_call_and_tried_again_next_time()
    {
        var attempts = 0;
        using var client = new DeferredChatClient(() =>
        {
            attempts++;
            throw new InvalidOperationException("Unable to find credentials");
        });

        for (var i = 0; i < 2; i++)
            await Assert
                .That(async () => await client.GetResponseAsync([]))
                .Throws<InvalidOperationException>();

        await Assert.That(attempts).IsEqualTo(2);
    }

    [Test]
    public async Task Bedrock_with_no_region_registers_no_client()
    {
        using var host = GatewayHost.Build(
            builder => builder.AddKungFoodBedrockModels(),
            ("Models:Provider", "Bedrock")
        );

        await Assert.That(host.Services.GetService<IChatClient>()).IsNull();
    }

    [Test]
    public async Task Anthropic_with_a_key_registers_a_client_and_without_one_registers_none()
    {
        using var keyed = GatewayHost.Build(
            builder => builder.AddKungFoodAnthropicModels(),
            ("Models:Provider", "Anthropic"),
            ("Models:Anthropic:ApiKey", "sk-ant-stand-in")
        );
        using var unkeyed = GatewayHost.Build(
            builder => builder.AddKungFoodAnthropicModels(),
            ("Models:Provider", "Anthropic")
        );

        await Assert.That(keyed.Services.GetService<IChatClient>()).IsNotNull();
        await Assert.That(unkeyed.Services.GetService<IChatClient>()).IsNull();
        var outcome = await unkeyed
            .Services.GetRequiredService<IModelGateway>()
            .AskAsync<Dish>(ModelCapability.ExtractRecipe, "i", "x");
        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
    }

    [Test]
    public async Task OpenAI_with_a_key_registers_a_client_and_without_one_registers_none()
    {
        using var keyed = GatewayHost.Build(
            builder => builder.AddKungFoodOpenAIModels(),
            ("Models:Provider", "OpenAI"),
            ("Models:OpenAI:ApiKey", "sk-stand-in")
        );
        using var unkeyed = GatewayHost.Build(
            builder => builder.AddKungFoodOpenAIModels(),
            ("Models:Provider", "OpenAI")
        );

        await Assert.That(keyed.Services.GetService<IChatClient>()).IsNotNull();
        await Assert.That(unkeyed.Services.GetService<IChatClient>()).IsNull();
    }
}
