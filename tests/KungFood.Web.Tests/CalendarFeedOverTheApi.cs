using System.Net;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveCalendarFeedController = KungFood.Web.Controllers.CalendarFeedController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with week plans and feeds held in memory.
public class CalendarFeedOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public async Task A_feed_that_is_off_reads_as_off_with_no_time()
    {
        using var site = Site();

        var status = await Feed(site).Get(Household, CancellationToken.None);

        await Assert.That(StatusOf(status)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(status), Json))
            .IsEqualTo("""{"on":false,"turnedOnAt":null}""");
    }

    [Test]
    public async Task Turning_it_on_is_a_201_with_the_secret_and_the_path_and_the_status_after_it_never_gives_the_secret_again()
    {
        using var site = Site();

        var turnedOn = await Feed(site).TurnOn(Household, CancellationToken.None);

        var address = ValueOf(turnedOn);
        var status = ValueOf(await Feed(site).Get(Household, CancellationToken.None));
        await Assert.That(StatusOf(turnedOn)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(address.Secret.Length).IsEqualTo(43);
        await Assert.That(address.Path).IsEqualTo($"/api/calendar/{address.Secret}.ics");
        await Assert.That(status.On).IsTrue();
        await Assert.That(status.TurnedOnAt).IsEqualTo(address.TurnedOnAt);
        await Assert.That(JsonSerializer.Serialize(status, Json)).DoesNotContain(address.Secret);
    }

    [Test]
    public async Task Turning_it_on_twice_is_a_409_and_a_new_address_for_a_feed_that_is_off_is_a_409()
    {
        using var site = Site();
        var off = await Feed(site).Replace(Household, CancellationToken.None);
        await Feed(site).TurnOn(Household, CancellationToken.None);

        var twice = await Feed(site).TurnOn(Household, CancellationToken.None);

        await Assert.That(StatusOf(off)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(off).Type).IsEqualTo("urn:kungfood:problem:calendar-feed-off");
        await Assert.That(StatusOf(twice)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(twice).Type)
            .IsEqualTo("urn:kungfood:problem:calendar-feed-already-on");
    }

    [Test]
    public async Task Turning_it_off_is_a_204_even_when_it_is_off_already()
    {
        using var site = Site();
        await Feed(site).TurnOn(Household, CancellationToken.None);

        var first = await Feed(site).TurnOff(Household, CancellationToken.None);
        var second = await Feed(site).TurnOff(Household, CancellationToken.None);

        var status = ValueOf(await Feed(site).Get(Household, CancellationToken.None));
        await Assert.That(first).IsTypeOf<NoContentResult>();
        await Assert.That(second).IsTypeOf<NoContentResult>();
        await Assert.That(status.On).IsFalse();
    }

    [Test]
    public async Task The_address_is_open_to_a_request_that_is_not_signed_in_and_answers_a_calendar_with_the_headers_that_keep_it_private()
    {
        using var site = Site();
        var address = ValueOf(await Feed(site).TurnOn(Household, CancellationToken.None));
        await Plan(
            site,
            Household,
            DateOnly.FromDateTime(DateTime.UtcNow),
            "Taking the family out"
        );
        using var client = site.CreateClient();

        var response = await client.GetAsync(address.Path);
        var text = await response.Content.ReadAsStringAsync();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.ToString())
            .IsEqualTo("text/calendar; charset=utf-8");
        await Assert.That(response.Headers.CacheControl?.Private).IsTrue();
        await Assert
            .That(response.Headers.CacheControl?.MaxAge)
            .IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert
            .That(response.Headers.GetValues("Referrer-Policy"))
            .IsEquivalentTo(["no-referrer"]);
        await Assert.That(text).StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n");
        await Assert.That(text).Contains("SUMMARY:Eating out\r\n");
        await Assert.That(text).Contains("Note: Taking the family out");
        await Assert.That(text).EndsWith("END:VCALENDAR\r\n");
    }

    [Test]
    public async Task Another_households_meals_are_not_in_the_feed()
    {
        using var site = Site();
        var address = ValueOf(await Feed(site).TurnOn(Household, CancellationToken.None));
        await Plan(site, Elsewhere, DateOnly.FromDateTime(DateTime.UtcNow), "Not ours");
        using var client = site.CreateClient();

        var text = await client.GetStringAsync(address.Path);

        await Assert.That(text).DoesNotContain("BEGIN:VEVENT");
    }

    [Test]
    public async Task An_unknown_replaced_turned_off_or_malformed_address_is_the_same_404_with_the_same_body()
    {
        using var site = Site();
        var first = ValueOf(await Feed(site).TurnOn(Household, CancellationToken.None));
        var replaced = ValueOf(await Feed(site).Replace(Household, CancellationToken.None));
        var live = $"/api/calendar/{replaced.Secret}.ics";
        await Feed(site).TurnOff(Household, CancellationToken.None);
        using var client = site.CreateClient();

        var answers = new List<(HttpStatusCode Status, string? Type, string Body)>();
        foreach (
            var path in new[]
            {
                first.Path,
                live,
                $"/api/calendar/{new string('a', 43)}.ics",
                "/api/calendar/short.ics",
                "/api/calendar/not-a-secret!.ics",
            }
        )
        {
            var response = await client.GetAsync(path);
            answers.Add(
                (
                    response.StatusCode,
                    response.Content.Headers.ContentType?.MediaType,
                    await response.Content.ReadAsStringAsync()
                )
            );
            await Assert
                .That(response.Headers.GetValues("Referrer-Policy"))
                .IsEquivalentTo(["no-referrer"]);
        }

        await Assert
            .That(answers.Select(a => a.Status).Distinct())
            .IsEquivalentTo([HttpStatusCode.NotFound]);
        await Assert
            .That(answers.Select(a => a.Type ?? "").Distinct())
            .IsEquivalentTo(["application/problem+json"]);
        await Assert.That(answers.Select(a => a.Body).Distinct().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task The_address_with_a_different_extension_or_none_is_not_the_feed()
    {
        using var site = Site();
        var address = ValueOf(await Feed(site).TurnOn(Household, CancellationToken.None));
        using var client = site.CreateClient();

        var bare = await client.GetAsync($"/api/calendar/{address.Secret}");
        var other = await client.GetAsync($"/api/calendar/{address.Secret}.ical");

        await Assert.That(bare.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_owner_endpoints_refuse_a_request_that_is_not_signed_in()
    {
        using var site = Site();
        using var client = site.CreateClient();

        var response = await client.GetAsync($"/api/households/{Household}/calendar-feed");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task Plan(
        WebApplicationFactory<Program> site,
        Guid household,
        DateOnly day,
        string note
    )
    {
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        await site
            .Services.GetRequiredService<IWeekPlanRepository>()
            .UpdateAsync(household, monday, plan =>
                WeekPlanRules.Add(
                    plan,
                    new PlannedMeal(
                        Guid.NewGuid(),
                        day,
                        0,
                        PlannedMealKind.EatingOut,
                        null,
                        null,
                        Rational.One,
                        [Account],
                        note
                    )
                )
            );
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
            })
        );

    private static LiveCalendarFeedController Feed(WebApplicationFactory<Program> site)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, Household)));
        return new LiveCalendarFeedController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
