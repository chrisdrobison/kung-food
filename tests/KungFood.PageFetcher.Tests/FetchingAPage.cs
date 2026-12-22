using System.IO.Compression;
using System.Text;
using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http;

namespace KungFood.PageFetcher.Tests;

public class FetchingAPage
{
    private const string Html = "<html><body><h1>Pancakes</h1></body></html>";

    [Test]
    public async Task A_good_page_comes_back_with_its_bytes_final_address_and_content_type_without_parameters()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/pancakes"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(Encoding.UTF8.GetString(outcome.Page!.Content)).IsEqualTo(Html);
        await Assert.That(outcome.Page.FinalUrl).IsEqualTo(site.BuildUrl("/pancakes"));
        await Assert.That(outcome.Page.ContentType).IsEqualTo("text/html");
    }

    [Test]
    [Arguments("text/html; charset=windows-1252", "windows-1252")]
    [Arguments("text/html; charset=\"ISO-8859-1\"", "ISO-8859-1")]
    [Arguments("text/html", null)]
    public async Task The_charset_the_site_named_is_kept_beside_the_content_type(
        string contentType,
        string? charset
    )
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.Headers.ContentType = contentType;
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/pancakes"));

        await Assert.That(outcome.Page!.ContentType).IsEqualTo("text/html");
        await Assert.That(outcome.Page.Charset).IsEqualTo(charset);
    }

    [Test]
    public async Task An_xhtml_page_is_accepted()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "application/xhtml+xml";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/x"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Page!.ContentType).IsEqualTo("application/xhtml+xml");
    }

    [Test]
    public async Task A_redirect_is_followed_by_hand_and_the_page_reports_where_it_ended()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            if (context.Request.Path == "/old")
            {
                context.Response.Redirect("/new");
                return;
            }

            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/old"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Page!.FinalUrl).IsEqualTo(site.BuildUrl("/new"));
    }

    [Test]
    public async Task More_than_five_redirects_fail_as_unreachable()
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            var next = int.Parse(context.Request.Path.Value!.TrimStart('/')) + 1;
            context.Response.Redirect($"/{next}");
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/0"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreachable);
        await Assert.That(site.Requests.Count).IsEqualTo(6);
    }

    [Test]
    public async Task Exactly_five_redirects_are_followed()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            var step = int.Parse(context.Request.Path.Value!.TrimStart('/'));
            if (step < 5)
            {
                context.Response.Redirect($"/{step + 1}");
                return;
            }

            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/0"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Page!.FinalUrl).IsEqualTo(site.BuildUrl("/5"));
    }

    [Test]
    [Arguments("application/json")]
    [Arguments("image/png")]
    [Arguments("application/pdf")]
    [Arguments("text/plain")]
    public async Task A_response_that_is_not_html_fails_as_not_a_web_page(string contentType)
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = contentType;
            await context.Response.WriteAsync("{}");
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/data"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAWebPage);
    }

    [Test]
    public async Task A_response_with_no_content_type_fails_as_not_a_web_page()
    {
        await using var site = await LocalSite.StartAsync(context =>
            context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(Html)).AsTask()
        );
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/bare"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAWebPage);
    }

    [Test]
    public async Task A_page_whose_declared_length_is_over_the_limit_fails_as_too_large()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(new string('a', 5_000));
        });
        await using var services = FetcherHost.Build(maxBytes: 1_000);

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/big"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task A_page_with_no_declared_length_is_cut_off_at_the_limit_while_it_is_read()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html";
            var chunk = Encoding.UTF8.GetBytes(new string('a', 1_024));
            while (!context.RequestAborted.IsCancellationRequested)
                await context.Response.Body.WriteAsync(chunk, context.RequestAborted);
        });
        await using var services = FetcherHost.Build(maxBytes: 10_000);

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/endless"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task A_small_download_that_inflates_past_the_limit_fails_as_too_large()
    {
        var squashed = new MemoryStream();
        await using (var gzip = new GZipStream(squashed, CompressionLevel.SmallestSize, true))
            await gzip.WriteAsync(new byte[200_000]);
        var bytes = squashed.ToArray();
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html";
            context.Response.Headers.ContentEncoding = "gzip";
            await context.Response.Body.WriteAsync(bytes);
        });
        await using var services = FetcherHost.Build(maxBytes: 10_000);

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/bomb"));

        await Assert.That(bytes.Length).IsLessThan(10_000);
        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task A_page_exactly_at_the_limit_is_kept()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(new string('a', 1_000));
        });
        await using var services = FetcherHost.Build(maxBytes: 1_000);

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/exact"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Page!.Content.Length).IsEqualTo(1_000);
    }

    [Test]
    public async Task A_site_that_is_slow_to_answer_fails_as_timed_out()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), context.RequestAborted);
        });
        await using var services = FetcherHost.Build(timeout: TimeSpan.FromMilliseconds(600));

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/slow"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_body_that_stalls_after_the_headers_fails_as_timed_out()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync("<html>");
            await context.Response.Body.FlushAsync();
            await Task.Delay(TimeSpan.FromSeconds(10), context.RequestAborted);
        });
        await using var services = FetcherHost.Build(timeout: TimeSpan.FromMilliseconds(600));

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/stall"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_caller_that_cancels_gets_the_cancellation_and_not_a_timeout()
    {
        await using var site = await LocalSite.StartAsync(context =>
            Task.Delay(TimeSpan.FromSeconds(10), context.RequestAborted)
        );
        await using var services = FetcherHost.Build();
        using var cancelled = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert
            .That(async () =>
                await services.GetFetcher().FetchAsync(site.BuildUrl("/x"), cancelled.Token)
            )
            .Throws<OperationCanceledException>();
    }

    [Test]
    [Arguments(404)]
    [Arguments(403)]
    [Arguments(500)]
    [Arguments(503)]
    public async Task A_status_other_than_success_fails_as_bad_status(int status)
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/recipe"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BadStatus);
    }

    [Test]
    public async Task A_redirect_with_no_location_fails_as_bad_status()
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.StatusCode = 302;
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/lost"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BadStatus);
    }

    [Test]
    public async Task A_site_nothing_listens_on_fails_as_unreachable()
    {
        Uri closed;
        await using (var site = await LocalSite.StartAsync(_ => Task.CompletedTask))
            closed = site.Address;
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(new Uri(closed, "/gone"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreachable);
    }

    [Test]
    public async Task The_request_names_the_fetcher_and_sends_no_cookies_even_when_the_site_sets_one()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            if (context.Request.Path == "/start")
            {
                context.Response.Headers.SetCookie = "session=abc; Path=/";
                context.Response.Redirect("/next");
                return;
            }

            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        await services.GetFetcher().FetchAsync(site.BuildUrl("/start"));

        var asked = site.Requests.ToList();
        await Assert.That(asked.Count).IsEqualTo(2);
        await Assert.That(asked.Select(r => r.UserAgent)).Contains("KungFoodImporter/1.0");
        await Assert.That(asked.Select(r => r.Cookie).Distinct()).IsEquivalentTo([""]);
    }

    [Test]
    public async Task A_page_the_sites_robots_file_disallows_is_fetched_and_the_file_is_never_asked_for()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            if (context.Request.Path == "/robots.txt")
            {
                context.Response.ContentType = "text/plain";
                await context.Response.WriteAsync("User-agent: *\nDisallow: /\n");
                return;
            }

            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(Html);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.GetFetcher().FetchAsync(site.BuildUrl("/pie"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(site.Requests.Select(r => r.Path)).IsEquivalentTo(["/pie"]);
    }
}
