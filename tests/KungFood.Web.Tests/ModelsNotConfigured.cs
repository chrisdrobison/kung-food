using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Web.Tests;

public class ModelsNotConfigured
{
    public sealed record Probe(string Title);

    [Test]
    public async Task With_no_provider_the_server_starts_and_the_model_is_unavailable()
    {
        using var site = new BuiltSite();

        var outcome = await site
            .Services.GetRequiredService<IModelGateway>()
            .AskAsync<Probe>(ModelCapability.ExtractRecipe, "Read it.", "A page.");

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Unavailable);
        await Assert
            .That(site.Services.GetRequiredService<ModelBudget>().MonthlyCapUsd)
            .IsEqualTo(1.00m);
    }

    [Test]
    public async Task Bedrock_named_with_no_credentials_on_the_machine_still_starts_the_server()
    {
        using var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder
                .UseSetting("Models:Provider", "Bedrock")
                .UseSetting("Models:Bedrock:Region", "us-east-1")
        );
        using var client = site.CreateClient();

        var health = await client.GetAsync("/api/auth/providers");

        await Assert.That(health.IsSuccessStatusCode).IsTrue();
        await Assert.That(site.Services.GetRequiredService<IModelGateway>()).IsNotNull();
    }
}
