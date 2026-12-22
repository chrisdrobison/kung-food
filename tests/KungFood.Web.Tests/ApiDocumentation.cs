using System.Text.Json.Nodes;

namespace KungFood.Web.Tests;

public class ApiDocumentation
{
    [Test]
    public async Task The_openapi_document_is_served_as_json_titled_for_the_app()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        var document = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/json");
        await Assert.That(document["info"]!["title"]!.ToString()).IsEqualTo("Kung Food");
    }

    [Test]
    public async Task The_document_names_no_server_so_it_reads_the_same_on_every_machine()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var document = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!.AsObject();

        await Assert.That(document.ContainsKey("servers")).IsFalse();
    }

    [Test]
    public async Task An_unknown_api_path_answers_with_problem_details()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/nope");
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert.That((int)problem["status"]!).IsEqualTo(404);
    }

    [Test]
    public async Task A_wrong_method_on_an_api_path_answers_with_problem_details()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/providers");
        request.Headers.Add("X-KF-Request", "1");
        var response = await client.SendAsync(request);

        await Assert.That((int)response.StatusCode).IsEqualTo(405);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
    }
}
