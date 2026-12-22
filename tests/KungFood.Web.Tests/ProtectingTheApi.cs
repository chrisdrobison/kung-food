using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Web.Tests;

public class ProtectingTheApi
{
    [Test]
    public async Task A_signed_out_request_for_the_signed_in_account_is_refused_without_redirecting_to_a_login_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync("/api/auth/me");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(response.Headers.Location).IsNull();
    }

    [Test]
    public async Task Signing_out_while_signed_out_is_refused_like_any_other_protected_endpoint()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.SendAsync(BuildPostRequest("/api/auth/sign-out"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_endpoint_added_under_api_is_protected_until_it_opts_out()
    {
        using var site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services
                    .AddControllers()
                    .AddApplicationPart(typeof(UnannotatedEndpointController).Assembly)
            )
        );
        using var client = site.CreateClient();

        var protectedByDefault = await client.GetAsync("/api/recipes");
        var optedOut = await client.GetAsync("/api/open");

        await Assert.That(protectedByDefault.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(optedOut.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("GET", "versions")]
    [Arguments("GET", "versions/2/changes?since=1")]
    [Arguments("POST", "versions/1/restore")]
    [Arguments("DELETE", "")]
    public async Task The_recipe_history_and_delete_endpoints_refuse_a_signed_out_request(
        string method,
        string path
    )
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/recipes/{Guid.NewGuid()}/{path}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_provider_list_and_the_apps_pages_stay_open_to_signed_out_visitors()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var providers = await client.GetAsync("/api/auth/providers");
        var page = await client.GetAsync("/some/route");

        await Assert.That(providers.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(page.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("POST")]
    [Arguments("PUT")]
    [Arguments("PATCH")]
    [Arguments("DELETE")]
    public async Task A_write_to_the_api_without_the_request_header_is_a_bad_request(string method)
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.SendAsync(
            new HttpRequestMessage(new HttpMethod(method), "/api/anything")
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_write_without_the_request_header_is_refused_as_problem_details()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.PostAsync("/api/auth/sign-in/begin", content: null);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:missing-request-header");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(400);
    }

    [Test]
    public async Task A_write_with_the_wrong_request_header_value_is_a_bad_request()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();
        var request = BuildPostRequest("/api/auth/sign-in/begin");
        request.Headers.Remove("X-KF-Request");
        request.Headers.Add("X-KF-Request", "0");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_write_with_the_request_header_gets_past_the_check()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.SendAsync(BuildPostRequest("/api/anything"));

        await Assert.That(response.StatusCode).IsNotEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(response.StatusCode).IsNotEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_outside_the_api_is_not_held_to_the_request_header()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.PostAsync("/some/route", content: null);

        await Assert.That(response.StatusCode).IsNotEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Beginning_a_sign_in_offers_options_for_any_passkey_on_the_configured_relying_party()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.SendAsync(BuildPostRequest("/api/auth/sign-in/begin"));
        var options = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(options.GetProperty("rpId").GetString())
            .IsEqualTo(StubbedWebRootSite.ServerDomain);
        await Assert.That(options.GetProperty("challenge").GetString()).IsNotEmpty();
        await Assert
            .That(options.GetProperty("userVerification").GetString())
            .IsEqualTo("required");
        await Assert
            .That(
                options.TryGetProperty("allowCredentials", out var allowed)
                    ? allowed.GetArrayLength()
                    : 0
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task The_cookie_carrying_the_sign_in_ceremony_is_http_only_secure_and_same_site_lax()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.SendAsync(BuildPostRequest("/api/auth/sign-in/begin"));
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();

        await Assert.That(cookies).IsNotEmpty();
        foreach (var cookie in cookies)
        {
            await Assert.That(cookie).Contains("httponly", StringComparison.OrdinalIgnoreCase);
            await Assert.That(cookie).Contains("secure", StringComparison.OrdinalIgnoreCase);
            await Assert.That(cookie).Contains("samesite=lax", StringComparison.OrdinalIgnoreCase);
        }
    }

    private static HttpRequestMessage BuildPostRequest(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-KF-Request", "1");
        return request;
    }
}
