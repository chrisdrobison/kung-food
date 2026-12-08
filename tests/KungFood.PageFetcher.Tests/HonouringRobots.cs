using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http;

namespace KungFood.PageFetcher.Tests;

public class HonouringRobots
{
    private static Task<LocalSite> Serving(string? robots) =>
        LocalSite.StartAsync(
            async context =>
            {
                context.Response.ContentType = "text/html";
                await context.Response.WriteAsync("<html>recipe</html>");
            },
            robots
        );

    [Test]
    public async Task A_path_the_site_disallows_for_every_crawler_is_not_fetched()
    {
        await using var site = await Serving("User-agent: *\nDisallow: /private\n");
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/private/pie"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
        await Assert.That(site.Requests.Select(r => r.Path)).IsEquivalentTo(["/robots.txt"]);
    }

    [Test]
    public async Task A_path_the_site_disallows_for_this_fetcher_by_name_is_not_fetched()
    {
        await using var site = await Serving(
            "User-agent: *\nAllow: /\n\nUser-agent: KungFoodImporter\nDisallow: /\n"
        );
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/pie"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
    }

    [Test]
    public async Task A_path_the_rules_leave_open_is_fetched()
    {
        await using var site = await Serving("User-agent: *\nDisallow: /private\n");
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/recipes/pie"));

        await Assert.That(outcome.IsFailed).IsFalse();
    }

    [Test]
    public async Task A_site_with_no_robots_file_allows_the_fetch()
    {
        await using var site = await Serving(null);
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/pie"));

        await Assert.That(outcome.IsFailed).IsFalse();
    }

    [Test]
    [Arguments(500)]
    [Arguments(403)]
    public async Task A_robots_file_that_cannot_be_read_allows_the_fetch(int status)
    {
        await using var site = await LocalSite.StartAsync(
            async context =>
            {
                context.Response.ContentType = "text/html";
                await context.Response.WriteAsync("<html>recipe</html>");
            },
            robotsHandler: context =>
            {
                context.Response.StatusCode = status;
                return Task.CompletedTask;
            }
        );
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/pie"));

        await Assert.That(outcome.IsFailed).IsFalse();
    }

    [Test]
    public async Task A_robots_file_that_hangs_does_not_stop_the_fetch()
    {
        await using var site = await LocalSite.StartAsync(
            async context =>
            {
                context.Response.ContentType = "text/html";
                await context.Response.WriteAsync("<html>recipe</html>");
            },
            robotsHandler: context => Task.Delay(TimeSpan.FromSeconds(30), context.RequestAborted)
        );
        await using var services = FetcherHost.Build(timeout: TimeSpan.FromSeconds(4));

        var outcome = await services.Fetcher().FetchAsync(site.Url("/pie"));

        await Assert.That(outcome.IsFailed).IsFalse();
    }

    [Test]
    public async Task Robots_is_read_again_for_the_site_a_redirect_leads_to()
    {
        await using var elsewhere = await Serving("User-agent: *\nDisallow: /\n");
        await using var first = await LocalSite.StartAsync(context =>
        {
            context.Response.Redirect(elsewhere.Url("/pie").AbsoluteUri);
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(first.Url("/pie"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
    }
}
