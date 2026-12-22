namespace KungFood.Web.Tests;

public class ScalarReference
{
    [Test]
    public async Task The_reference_page_is_served_in_development()
    {
        using var site = new StubbedWebRootSite("Development");
        using var client = site.CreateClient();

        var response = await client.GetAsync("/scalar");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("text/html");
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsNotEqualTo(StubbedWebRootSite.IndexHtml);
    }

    [Test]
    [Arguments("/scalar")]
    [Arguments("/openapi/v1.json")]
    public async Task The_reference_and_its_document_are_not_served_in_production(string path)
    {
        using var site = new StubbedWebRootSite("Production");
        using var client = site.CreateClient();

        var response = await client.GetAsync(path);

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsNotEqualTo(StubbedWebRootSite.IndexHtml);
    }

    [Test]
    public async Task The_api_still_answers_in_production()
    {
        using var site = new StubbedWebRootSite("Production");
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/auth/providers");

        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("\"google\"");
    }
}
