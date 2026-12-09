using System.IO.Compression;
using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http;

namespace KungFood.PageFetcher.Tests;

public class FetchingAnImage
{
    private static readonly byte[] Picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5];

    private static async Task Serve(HttpContext context, string contentType = "image/jpeg")
    {
        context.Response.ContentType = contentType;
        await context.Response.Body.WriteAsync(Picture);
    }

    [Test]
    public async Task A_good_image_comes_back_with_its_bytes_final_address_and_content_type_without_parameters()
    {
        await using var site = await LocalSite.StartAsync(context =>
            Serve(context, "image/jpeg; charset=binary")
        );
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Image!.Content).IsEquivalentTo(Picture);
        await Assert.That(outcome.Image.FinalUrl).IsEqualTo(site.Url("/p.jpg"));
        await Assert.That(outcome.Image.ContentType).IsEqualTo("image/jpeg");
    }

    [Test]
    [Arguments("application/octet-stream")]
    [Arguments("binary/octet-stream")]
    public async Task An_image_served_as_plain_bytes_is_left_to_the_decoder(string contentType)
    {
        await using var site = await LocalSite.StartAsync(context => Serve(context, contentType));
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p"));

        await Assert.That(outcome.IsFailed).IsFalse();
    }

    [Test]
    [Arguments("text/html")]
    [Arguments("application/json")]
    [Arguments("application/pdf")]
    public async Task A_response_that_is_not_an_image_fails_as_not_a_web_page_for_the_caller_to_name(
        string contentType
    )
    {
        await using var site = await LocalSite.StartAsync(context => Serve(context, contentType));
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAWebPage);
    }

    [Test]
    public async Task A_redirect_is_followed_by_hand_and_the_image_reports_where_it_ended()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            if (context.Request.Path == "/old")
            {
                context.Response.Redirect("/new.jpg");
                return;
            }

            await Serve(context);
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/old"));

        await Assert.That(outcome.Image!.FinalUrl).IsEqualTo(site.Url("/new.jpg"));
    }

    [Test]
    [Arguments("http://169.254.169.254/latest/meta-data/")]
    [Arguments("http://10.0.0.5/admin.jpg")]
    [Arguments("http://192.168.0.1/p.jpg")]
    [Arguments("http://[fd00:ec2::254]/p.jpg")]
    [Arguments("ftp://127.0.0.1/p.jpg")]
    [Arguments("http://user:secret@127.0.0.1/p.jpg")]
    public async Task A_redirect_to_a_blocked_address_is_refused_and_not_followed(string target)
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.Redirect(target);
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    [Arguments("http://127.0.0.1/p.jpg")]
    [Arguments("http://[::1]/p.jpg")]
    [Arguments("http://10.1.2.3/p.jpg")]
    [Arguments("http://169.254.169.254/latest/meta-data/")]
    [Arguments("http://2130706433/p.jpg")]
    [Arguments("http://recipes.example:8080/p.jpg")]
    [Arguments("ftp://recipes.example/p.jpg")]
    [Arguments("file:///etc/passwd")]
    public async Task An_address_that_is_not_public_or_not_plain_http_is_refused_before_any_connection(
        string url
    )
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.Fetcher().FetchImageAsync(new Uri(url));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    public async Task A_name_that_resolves_to_loopback_is_refused_when_the_socket_would_connect()
    {
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.Fetcher().FetchImageAsync(new Uri("http://localhost/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
    }

    [Test]
    public async Task Loopback_is_refused_for_an_image_unless_the_test_only_option_is_set()
    {
        await using var site = await LocalSite.StartAsync(context => Serve(context));
        await using var services = FetcherHost.Build(allowLoopback: false);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BlockedAddress);
        await Assert.That(site.Requests).IsEmpty();
    }

    [Test]
    public async Task An_image_larger_than_its_limit_is_refused_from_its_declared_length()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/jpeg";
            context.Response.ContentLength = 5_000;
            await context.Response.Body.WriteAsync(new byte[5_000]);
        });
        await using var services = FetcherHost.Build(imageMaxBytes: 1_000);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/big.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task An_image_with_no_declared_length_is_cut_off_at_the_limit_while_it_is_read()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/jpeg";
            var chunk = new byte[1_024];
            while (!context.RequestAborted.IsCancellationRequested)
                await context.Response.Body.WriteAsync(chunk, context.RequestAborted);
        });
        await using var services = FetcherHost.Build(imageMaxBytes: 10_000);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/endless.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task A_small_download_that_inflates_past_the_image_limit_fails_as_too_large()
    {
        var squashed = new MemoryStream();
        await using (var gzip = new GZipStream(squashed, CompressionLevel.SmallestSize, true))
            await gzip.WriteAsync(new byte[200_000]);
        var bytes = squashed.ToArray();
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/png";
            context.Response.Headers.ContentEncoding = "gzip";
            await context.Response.Body.WriteAsync(bytes);
        });
        await using var services = FetcherHost.Build(imageMaxBytes: 10_000);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/bomb.png"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TooLarge);
    }

    [Test]
    public async Task An_image_has_its_own_limit_apart_from_the_pages()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/jpeg";
            await context.Response.Body.WriteAsync(new byte[50_000]);
        });
        await using var services = FetcherHost.Build(maxBytes: 1_000, imageMaxBytes: 60_000);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.IsFailed).IsFalse();
        await Assert.That(outcome.Image!.Content.Length).IsEqualTo(50_000);
    }

    [Test]
    public async Task An_image_exactly_at_the_limit_is_kept()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/jpeg";
            await context.Response.Body.WriteAsync(new byte[1_000]);
        });
        await using var services = FetcherHost.Build(imageMaxBytes: 1_000);

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/exact.jpg"));

        await Assert.That(outcome.Image!.Content.Length).IsEqualTo(1_000);
    }

    [Test]
    public async Task A_site_that_is_slow_to_answer_fails_as_timed_out_on_the_images_own_clock()
    {
        await using var site = await LocalSite.StartAsync(context =>
            Task.Delay(TimeSpan.FromSeconds(10), context.RequestAborted)
        );
        await using var services = FetcherHost.Build(
            timeout: TimeSpan.FromSeconds(30),
            imageTimeout: TimeSpan.FromMilliseconds(600)
        );

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/slow.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_body_that_stalls_after_the_headers_fails_as_timed_out()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            context.Response.ContentType = "image/jpeg";
            await context.Response.Body.WriteAsync(Picture);
            await context.Response.Body.FlushAsync();
            await Task.Delay(TimeSpan.FromSeconds(10), context.RequestAborted);
        });
        await using var services = FetcherHost.Build(imageTimeout: TimeSpan.FromMilliseconds(600));

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/stall.jpg"));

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
                await services.Fetcher().FetchImageAsync(site.Url("/x.jpg"), cancelled.Token)
            )
            .Throws<OperationCanceledException>();
    }

    [Test]
    [Arguments(404)]
    [Arguments(403)]
    [Arguments(500)]
    public async Task A_status_other_than_success_fails_as_bad_status(int status)
    {
        await using var site = await LocalSite.StartAsync(context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.BadStatus);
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

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/0"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.Unreachable);
    }

    [Test]
    public async Task An_image_a_robots_file_disallows_is_not_fetched()
    {
        await using var site = await LocalSite.StartAsync(
            context => Serve(context),
            robots: "User-agent: *\nDisallow: /private/\n"
        );
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchImageAsync(site.Url("/private/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
        await Assert.That(site.Requests.Select(r => r.Path)).DoesNotContain("/private/p.jpg");
    }

    [Test]
    public async Task The_request_names_the_fetcher_asks_for_images_and_sends_no_cookies()
    {
        await using var site = await LocalSite.StartAsync(async context =>
        {
            if (context.Request.Path == "/start.jpg")
            {
                context.Response.Headers.SetCookie = "session=abc; Path=/";
                context.Response.Redirect("/next.jpg");
                return;
            }

            await Serve(context);
        });
        await using var services = FetcherHost.Build();

        await services.Fetcher().FetchImageAsync(site.Url("/start.jpg"));

        var asked = site.Requests.Where(r => r.Path != "/robots.txt").ToList();
        await Assert.That(asked.Count).IsEqualTo(2);
        await Assert
            .That(asked.Select(r => r.UserAgent).Distinct())
            .IsEquivalentTo(["KungFoodImporter/1.0"]);
        await Assert.That(asked.Select(r => r.Cookie).Distinct()).IsEquivalentTo([""]);
    }

    [Test]
    public async Task A_page_fetch_still_refuses_an_image_and_takes_html_only()
    {
        await using var site = await LocalSite.StartAsync(context => Serve(context));
        await using var services = FetcherHost.Build();

        var outcome = await services.Fetcher().FetchAsync(site.Url("/p.jpg"));

        await Assert.That(outcome.Failure).IsEqualTo(ImportFailure.NotAWebPage);
    }
}
