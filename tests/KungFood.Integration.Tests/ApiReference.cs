using Aspire.Hosting.Testing;

namespace KungFood.Integration.Tests;

public class ApiReference
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_system_started_by_the_app_host_serves_the_scalar_page_and_the_openapi_document()
    {
        using var client = System.App.CreateHttpClient("api");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        var scalar = await client.GetAsync("/scalar", timeout.Token);
        var document = await client.GetStringAsync("/openapi/v1.json", timeout.Token);

        await Assert.That((int)scalar.StatusCode).IsEqualTo(200);
        await Assert.That(scalar.Content.Headers.ContentType?.MediaType).IsEqualTo("text/html");
        await Assert.That(document).Contains("\"operationId\": \"GetExternalProviders\"");
    }
}
