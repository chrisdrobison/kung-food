using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http;

namespace KungFood.PageFetcher.Tests;

public class RefusingBlockedAddresses
{
    [Test]
    [Arguments("http://127.0.0.1/recipe")]
    [Arguments("http://[::1]/recipe")]
    [Arguments("http://[::ffff:127.0.0.1]/recipe")]
    [Arguments("http://10.1.2.3/recipe")]
    [Arguments("http://172.16.0.9/recipe")]
    [Arguments("http://192.168.1.1/recipe")]
    [Arguments("http://169.254.169.254/latest/meta-data/")]
    [Arguments("http://100.64.0.1/recipe")]
    [Arguments("http://0.0.0.0/recipe")]
    [Arguments("http://224.0.0.1/recipe")]
    [Arguments("http://[fd00:ec2::254]/latest/meta-data/")]
    [Arguments("http://[fe80::1]/recipe")]
    [Arguments("http://[::ffff:169.254.169.254]/recipe")]
    [Arguments("http://2130706433/recipe")]
    [Arguments("http://0x7f.1/recipe")]
    public async Task An_address_written_as_a_non_public_ip_is_refused_before_any_connection(
        string url
    )
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.GetFetcher().FetchAsync(new Uri(url));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    public async Task A_name_that_resolves_to_loopback_is_refused_when_the_socket_would_connect()
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.GetFetcher().FetchAsync(new Uri("http://localhost/recipe"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    public async Task Loopback_is_refused_unless_the_test_only_option_is_set()
    {
        await using var site = await LocalSite.StartAsync(_ => Task.CompletedTask);
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/recipe"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
        await Assert.That(site.Requests).IsEmpty();
    }

    [Test]
    [Arguments("http://169.254.169.254/latest/meta-data/")]
    [Arguments("http://10.0.0.5/admin")]
    [Arguments("http://192.168.0.1/")]
    [Arguments("http://[fd00:ec2::254]/")]
    [Arguments("http://[::ffff:10.0.0.5]/")]
    [Arguments("ftp://127.0.0.1/recipe")]
    [Arguments("http://user:secret@127.0.0.1/recipe")]
    public async Task A_redirect_to_a_blocked_address_is_refused_and_not_followed(string target)
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.Redirect(target);
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/recipe"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    [Arguments("http://recipes.example:8080/pancakes")]
    [Arguments("https://recipes.example:8443/pancakes")]
    [Arguments("http://recipes.example:22/pancakes")]
    public async Task A_port_other_than_the_default_is_refused_before_any_connection(string url)
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.GetFetcher().FetchAsync(new Uri(url));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    [Arguments("ftp://recipes.example/pancakes")]
    [Arguments("file:///etc/passwd")]
    [Arguments("https://user:secret@recipes.example/pancakes")]
    public async Task An_address_that_is_not_plain_http_or_https_is_refused(string url)
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.GetFetcher().FetchAsync(new Uri(url));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }
}
