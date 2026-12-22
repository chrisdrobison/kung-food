using System.Net;
using System.Text;
using KungFood.Domain.OAuth;
using Microsoft.AspNetCore.Http;

namespace KungFood.PageFetcher.Tests;

public class FetchingAClientMetadataDocument
{
    private static Task Serve(
        HttpContext context,
        string body,
        string type = "application/json",
        string? cache = null
    )
    {
        context.Response.ContentType = type;
        if (cache is not null)
            context.Response.Headers.CacheControl = cache;
        return context.Response.WriteAsync(body);
    }

    [Test]
    public async Task A_good_document_comes_back_with_its_name_and_redirects()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson())
        );
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Failure).IsNull();
        await Assert.That(outcome.Document!.ClientName).IsEqualTo("Claude");
        await Assert
            .That(outcome.Document.RedirectUris)
            .IsEquivalentTo(["https://claude.ai/api/mcp/auth_callback"]);
        await Assert.That(site.Requests.Single().Path).IsEqualTo("/oauth/client.json");
    }

    [Test]
    public async Task A_json_media_type_with_a_suffix_is_json()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(), "application/client+json")
        );
        await using var services = ClientMetadataHost.Build(site);

        await Assert
            .That(
                (await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId)).Document
            )
            .IsNotNull();
    }

    [Test]
    public async Task A_redirect_is_not_followed_and_is_a_bad_status()
    {
        await using var other = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson())
        );
        await using var site = await LocalSite.StartAsync(c =>
        {
            c.Response.StatusCode = 302;
            c.Response.Headers.Location = other.BuildUrl("/oauth/client.json").ToString();
            return Task.CompletedTask;
        });
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.BadStatus);
        await Assert.That(other.Requests).IsEmpty();
    }

    [Test]
    [Arguments(404)]
    [Arguments(500)]
    [Arguments(204)]
    public async Task Any_status_but_200_is_a_bad_status(int status)
    {
        await using var site = await LocalSite.StartAsync(c =>
        {
            c.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        await using var services = ClientMetadataHost.Build(site);

        await Assert
            .That(
                (await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId)).Failure
            )
            .IsEqualTo(ClientMetadataFailure.BadStatus);
    }

    [Test]
    public async Task A_body_over_five_kilobytes_is_too_large_whether_or_not_it_says_how_long_it_is()
    {
        var padding = new string('x', 6000);
        await using var declared = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(extra: $"\"x\":\"{padding}\""))
        );
        await using var unsaid = await LocalSite.StartAsync(async c =>
        {
            c.Response.ContentType = "application/json";
            var body = Encoding.UTF8.GetBytes(
                ClientMetadataHost.BuildDocumentJson(extra: $"\"x\":\"{padding}\"")
            );
            await c.Response.Body.WriteAsync(body.AsMemory(0, 2000));
            await c.Response.Body.FlushAsync();
            await c.Response.Body.WriteAsync(body.AsMemory(2000));
        });
        await using var first = ClientMetadataHost.Build(declared);
        await using var second = ClientMetadataHost.Build(unsaid);

        await Assert
            .That((await first.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId)).Failure)
            .IsEqualTo(ClientMetadataFailure.TooLarge);
        await Assert
            .That((await second.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId)).Failure)
            .IsEqualTo(ClientMetadataFailure.TooLarge);
    }

    [Test]
    public async Task A_page_that_is_not_json_is_refused()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, "<html></html>", "text/html")
        );
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.DocumentRefused);
    }

    [Test]
    public async Task A_document_the_rules_refuse_is_refused_with_the_problem()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(
                c,
                ClientMetadataHost.BuildDocumentJson(
                    extra: "\"token_endpoint_auth_method\":\"private_key_jwt\""
                )
            )
        );
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.DocumentRefused);
        await Assert
            .That(outcome.Problem)
            .IsEqualTo(ClientMetadataProblem.AuthenticationMethodNotSupported);
    }

    [Test]
    public async Task A_document_that_names_another_client_id_is_refused()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson("https://claude.ai/oauth/other.json"))
        );
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Problem).IsEqualTo(ClientMetadataProblem.ClientIdDiffers);
    }

    [Test]
    public async Task A_slow_answer_is_a_timeout()
    {
        await using var site = await LocalSite.StartAsync(async c =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), c.RequestAborted);
            await Serve(c, ClientMetadataHost.BuildDocumentJson());
        });
        await using var services = ClientMetadataHost.Build(
            site,
            timeout: TimeSpan.FromMilliseconds(300)
        );

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.TimedOut);
    }

    [Test]
    [Arguments("https://evil.example/oauth/client.json")]
    [Arguments("https://claude.ai.evil.example/oauth/client.json")]
    [Arguments("http://claude.ai/oauth/client.json")]
    [Arguments("https://claude.ai/")]
    [Arguments("https://claude.ai:8443/oauth/client.json")]
    [Arguments("not a url")]
    public async Task A_client_id_that_is_not_an_https_address_with_a_path_on_an_allowed_host_is_never_fetched(
        string clientId
    )
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(clientId))
        );
        await using var services = ClientMetadataHost.Build(site);

        var outcome = await services.GetMetadataSource().GetAsync(clientId);

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.ClientIdNotAllowed);
        await Assert.That(site.Requests).IsEmpty();
    }

    [Test]
    public async Task A_host_the_server_was_told_to_allow_is_fetched()
    {
        const string id = "https://assistant.home.example/c.json";
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(id))
        );
        await using var services = ClientMetadataHost.Build(
            site,
            extraHosts: ["assistant.home.example"]
        );

        await Assert.That((await services.GetMetadataSource().GetAsync(id)).Document).IsNotNull();
        await Assert
            .That(
                (await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId)).Failure
            )
            .IsNotEqualTo(ClientMetadataFailure.ClientIdNotAllowed);
        await Assert
            .That(
                (
                    await services.GetMetadataSource().GetAsync("https://other.example/c.json")
                ).Failure
            )
            .IsEqualTo(ClientMetadataFailure.ClientIdNotAllowed);
    }

    [Test]
    [Arguments("localhost")]
    [Arguments("169.254.169.254")]
    [Arguments("10.0.0.5")]
    public async Task An_allowed_host_that_is_not_a_public_address_is_never_connected_to(
        string host
    )
    {
        await using var services = ClientMetadataHost.Build(extraHosts: [host]);

        var outcome = await services
            .GetMetadataSource()
            .GetAsync($"https://{host}/oauth/client.json");

        await Assert.That(outcome.Failure).IsEqualTo(ClientMetadataFailure.Unreachable);
        await Assert.That(outcome.Document).IsNull();
    }

    [Test]
    public async Task A_good_document_is_kept_for_the_time_its_headers_give_and_fetched_again_after()
    {
        var clock = new ManualTime(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(), cache: "max-age=600")
        );
        await using var services = ClientMetadataHost.Build(site, clock: clock);

        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        clock.Advance(TimeSpan.FromMinutes(9));
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await Assert.That(site.Requests.Count).IsEqualTo(1);

        clock.Advance(TimeSpan.FromMinutes(2));
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await Assert.That(site.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_document_is_kept_for_at_most_a_day_whatever_its_headers_say()
    {
        var clock = new ManualTime(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(), cache: "max-age=31536000")
        );
        await using var services = ClientMetadataHost.Build(site, clock: clock);

        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        clock.Advance(TimeSpan.FromHours(23));
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await Assert.That(site.Requests.Count).IsEqualTo(1);

        clock.Advance(TimeSpan.FromHours(2));
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await Assert.That(site.Requests.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("no-store")]
    [Arguments("no-cache")]
    [Arguments("max-age=0")]
    public async Task A_document_the_headers_say_not_to_keep_is_fetched_every_time(string cache)
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson(), cache: cache)
        );
        await using var services = ClientMetadataHost.Build(site);

        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(site.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_error_is_never_kept_so_the_next_ask_fetches_again_and_a_fixed_document_is_taken()
    {
        var broken = true;
        await using var site = await LocalSite.StartAsync(c =>
        {
            if (broken)
            {
                c.Response.StatusCode = 500;
                return Task.CompletedTask;
            }

            return Serve(c, ClientMetadataHost.BuildDocumentJson(), cache: "max-age=600");
        });
        await using var services = ClientMetadataHost.Build(site);

        var first = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        broken = false;
        var second = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(first.Failure).IsEqualTo(ClientMetadataFailure.BadStatus);
        await Assert.That(second.Document).IsNotNull();
        await Assert.That(site.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_document_the_rules_refuse_is_never_kept()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(
                c,
                ClientMetadataHost.BuildDocumentJson(extra: "\"client_secret\":\"x\""),
                cache: "max-age=600"
            )
        );
        await using var services = ClientMetadataHost.Build(site);

        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);
        await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(site.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Without_the_test_setting_loopback_is_refused_so_the_local_server_is_never_asked()
    {
        await using var site = await LocalSite.StartAsync(c =>
            Serve(c, ClientMetadataHost.BuildDocumentJson())
        );
        await using var services = ClientMetadataHost.Build(site: null);

        var outcome = await services.GetMetadataSource().GetAsync(ClientMetadataHost.ClientId);

        await Assert.That(outcome.Document).IsNull();
        await Assert.That(site.Requests).IsEmpty();
    }
}
