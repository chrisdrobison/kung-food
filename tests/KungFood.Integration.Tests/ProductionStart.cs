using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace KungFood.Integration.Tests;

public class ProductionStart
{
    [Test]
    [NotInParallel]
    public async Task The_api_starts_in_production_from_pre_generated_handler_code()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            ["--PersistData=false", "--Models:Provider=None"],
            cts.Token
        );
        builder
            .Resources.Single(resource => resource.Name == "api")
            .Annotations.Add(
                new EnvironmentCallbackAnnotation("ASPNETCORE_ENVIRONMENT", () => "Production")
            );
        await using var app = await builder.BuildAsync(cts.Token);

        await app.StartAsync(cts.Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);

        using var client = app.CreateHttpClient("api");
        var health = await client.GetStringAsync("/health", cts.Token);
        // Only Development serves the OpenAPI document, so this shows the API really ran as Production.
        var document = await client.GetAsync("/openapi/v1.json", cts.Token);

        await Assert.That(health).IsEqualTo("Healthy");
        await Assert.That((int)document.StatusCode).IsEqualTo(404);
    }
}
