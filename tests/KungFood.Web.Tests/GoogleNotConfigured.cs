using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace KungFood.Web.Tests;

public class GoogleNotConfigured
{
    [Test]
    public async Task The_server_starts_and_says_no_provider_is_available()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var providers = await client.GetFromJsonAsync<JsonElement>("/api/auth/providers");

        await Assert.That(providers.GetProperty("google").GetBoolean()).IsFalse();
    }

    [Test]
    [Arguments("/api/auth/google/sign-in")]
    [Arguments("/api/auth/google/sign-in/complete")]
    public async Task A_signed_out_visitor_is_told_google_is_not_set_up(string path)
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync(path);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:external-sign-in-not-configured");
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
    }

    [Test]
    [Arguments("/api/auth/google/sign-in")]
    [Arguments("/api/auth/google/sign-in/complete")]
    public async Task A_browser_is_sent_back_to_the_sign_in_page_with_the_refusal_named(string path)
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient(new() { AllowAutoRedirect = false });
        using var navigation = new HttpRequestMessage(HttpMethod.Get, path);
        navigation.Headers.Accept.ParseAdd("text/html");

        var response = await client.SendAsync(navigation);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert
            .That(response.Headers.Location!.OriginalString)
            .IsEqualTo("/sign-in?problem=external-sign-in-not-configured");
    }

    [Test]
    [Arguments("/api/auth/google/link")]
    [Arguments("/api/auth/google/link/complete")]
    public async Task Linking_needs_a_session_before_it_says_anything_else(string path)
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync(path);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Listing_sign_in_methods_needs_a_session()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/auth/sign-in-methods");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_client_id_without_a_secret_stops_the_server_starting()
    {
        using var site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
            builder.UseSetting("Google:ClientId", "a-client")
        );

        await Assert.That(() => site.CreateClient()).Throws<InvalidOperationException>();
    }
}
