using System.Net;
using KungFood.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.PageFetcher.Tests;

/// <summary>What reaches an address a household chose.</summary>
public class ReachingPublicAddressesOnly
{
    [Test]
    [Arguments("https://127.0.0.1/v1")]
    [Arguments("https://127.1/v1")]
    [Arguments("https://2130706433/v1")]
    [Arguments("https://10.0.0.5/v1")]
    [Arguments("https://[::1]/v1")]
    [Arguments("https://[::ffff:10.0.0.1]/v1")]
    [Arguments("https://[fe80::1%25en0]/v1")]
    [Arguments("https://169.254.169.254/latest")]
    [Arguments("https://localhost/v1")]
    public async Task An_address_that_leads_anywhere_private_is_not_public(string address)
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var leads = await GetPublicWeb(services).LeadsToPublicAsync(new Uri(address));

        await Assert.That(leads).IsFalse();
    }

    [Test]
    [Arguments("https://8.8.8.8/v1")]
    [Arguments("https://[2606:4700:4700::1111]/v1")]
    public async Task A_public_address_is_public(string address)
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var leads = await GetPublicWeb(services).LeadsToPublicAsync(new Uri(address));

        await Assert.That(leads).IsTrue();
    }

    [Test]
    public async Task No_connection_is_opened_to_an_address_that_is_not_public()
    {
        await using var site = await LocalSite.StartAsync(_ => Task.CompletedTask);
        await using var services = FetcherHost.Build(allowLoopback: false);
        var web = GetPublicWeb(services);
        using var client = new HttpClient(web.CreateHandler());

        var failure = await Assert
            .That(async () => await client.GetAsync(site.BuildUrl("/v1")))
            .Throws<HttpRequestException>();

        await Assert.That(web.IsRefusal(failure!)).IsTrue();
        await Assert.That(site.Requests).IsEmpty();
    }

    [Test]
    public async Task A_redirect_is_not_followed()
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
            context.Response.Headers.Location = "/elsewhere";
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();
        using var client = new HttpClient(GetPublicWeb(services).CreateHandler());

        using var response = await client.GetAsync(site.BuildUrl("/v1"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.TemporaryRedirect);
        await Assert.That(site.Requests.Single().Path).IsEqualTo("/v1");
    }

    [Test]
    public async Task A_cookie_set_for_one_household_is_not_sent_for_the_next()
    {
        var cookies = new List<string>();
        await using var site = await LocalSite.StartAsync(context =>
        {
            cookies.Add(context.Request.Headers.Cookie.ToString());
            context.Response.Headers.SetCookie = "household=first";
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();
        using var client = new HttpClient(GetPublicWeb(services).CreateHandler());

        using var first = await client.GetAsync(site.BuildUrl("/v1"));
        using var second = await client.GetAsync(site.BuildUrl("/v1"));

        await Assert.That(cookies).IsEquivalentTo(["", ""]);
    }

    [Test]
    [NotInParallel]
    public async Task The_servers_proxy_is_not_used_so_the_address_checked_is_the_one_connected_to()
    {
        const string Host = "service.kungfood.test";
        await using var proxy = await LocalSite.StartAsync(_ => Task.CompletedTask);
        await using var services = FetcherHost.Build();
        using var client = new HttpClient(GetPublicWeb(services).CreateHandler());
        var before = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new ProxyForOneHost(Host, proxy.Address);
        try
        {
            await Assert
                .That(async () => await client.GetAsync($"http://{Host}/v1"))
                .Throws<HttpRequestException>();
        }
        finally
        {
            HttpClient.DefaultProxy = before;
        }

        await Assert.That(proxy.Requests).IsEmpty();
    }

    [Test]
    public async Task An_answer_without_end_is_stopped_at_the_size_limit()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            var chunk = new byte[64 * 1024];
            // Far past the limit, and then an end, so a handler with no limit fails the test rather than hanging it.
            for (var i = 0; i < 400 && !context.RequestAborted.IsCancellationRequested; i++)
                await context.Response.Body.WriteAsync(chunk);
        });
        await using var services = FetcherHost.Build();
        var web = GetPublicWeb(services);
        using var client = new HttpClient(web.CreateHandler());

        var failure = await Assert
            .That(async () =>
                await client.GetAsync(
                    site.BuildUrl("/v1"),
                    HttpCompletionOption.ResponseHeadersRead
                )
            )
            .Throws<HttpRequestException>();

        await Assert.That(web.IsRefusal(failure!)).IsFalse();
    }

    private static IPublicWeb GetPublicWeb(ServiceProvider services) =>
        services.GetRequiredService<IPublicWeb>();
}
