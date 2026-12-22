using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Domain.Calendar;

namespace KungFood.Web.Tests;

/// <summary>
/// The calendar feed endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the feed
/// holds and when it works is tested on Postgres, in KungFood.Integration.Tests/Calendar.
/// </summary>
public class CalendarFeedOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly DateTimeOffset TurnedOn = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly string Secret = new('a', 43);
    private static readonly string Root = $"/api/households/{Household}/calendar-feed";

    [Test]
    public async Task A_feed_that_is_off_reads_as_a_200_of_off_with_no_time()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetCalendarFeedStatus>(q => q.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok<CalendarFeed?>(null));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"on":false,"turnedOnAt":null}""");
    }

    [Test]
    public async Task A_feed_that_is_on_reads_as_a_200_of_on_with_the_time_and_never_the_secret()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetCalendarFeedStatus>(q => q.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok<CalendarFeed?>(new CalendarFeed(Household, TurnedOn)));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"on":true,"turnedOnAt":"2026-12-07T09:00:00+00:00"}""");
    }

    [Test]
    public async Task Turning_it_on_is_a_201_with_the_secret_the_path_to_subscribe_to_and_the_time()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TurnOnCalendarFeed>(c => c.Caller.HouseholdId == Household)
            .RespondWith(
                Result.Ok(new IssuedCalendarFeed(new CalendarFeed(Household, TurnedOn), Secret))
            );

        var response = await site.CreateClient(Sam).PostAsync(Root, null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var address = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(address.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["secret", "path", "turnedOnAt"]);
        await Assert.That(address.GetProperty("secret").GetString()).IsEqualTo(Secret);
        await Assert
            .That(address.GetProperty("path").GetString())
            .IsEqualTo($"/api/calendar/{Secret}.ics");
        await Assert
            .That(address.GetProperty("turnedOnAt").GetDateTimeOffset())
            .IsEqualTo(TurnedOn);
    }

    [Test]
    public async Task Turning_it_on_when_it_is_on_is_a_409_with_the_already_on_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TurnOnCalendarFeed>(c => c.Caller.HouseholdId == Household)
            .RespondWith(Result.Fail<IssuedCalendarFeed>(new CalendarFeedAlreadyOn()));

        var response = await site.CreateClient(Sam).PostAsync(Root, null);

        await ExpectProblem(response, 409, "calendar-feed-already-on");
    }

    [Test]
    public async Task A_new_address_is_a_200_with_the_secret_the_path_and_the_time_it_was_first_turned_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReplaceCalendarFeed>(c => c.Caller.HouseholdId == Household)
            .RespondWith(
                Result.Ok(new IssuedCalendarFeed(new CalendarFeed(Household, TurnedOn), Secret))
            );

        var response = await site.CreateClient(Sam).PostAsync($"{Root}/replacement", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var address = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(address.GetProperty("secret").GetString()).IsEqualTo(Secret);
        await Assert
            .That(address.GetProperty("path").GetString())
            .IsEqualTo($"/api/calendar/{Secret}.ics");
        await Assert
            .That(address.GetProperty("turnedOnAt").GetDateTimeOffset())
            .IsEqualTo(TurnedOn);
    }

    [Test]
    public async Task A_new_address_for_a_feed_that_is_off_is_a_409_with_the_off_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReplaceCalendarFeed>(c => c.Caller.HouseholdId == Household)
            .RespondWith(Result.Fail<IssuedCalendarFeed>(new CalendarFeedOff()));

        var response = await site.CreateClient(Sam).PostAsync($"{Root}/replacement", null);

        await ExpectProblem(response, 409, "calendar-feed-off");
    }

    [Test]
    public async Task Turning_it_off_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TurnOffCalendarFeed>(c => c.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("");
    }

    [Test]
    public async Task The_address_is_open_to_a_request_that_is_not_signed_in_and_answers_the_text_as_a_calendar_that_stays_private()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReadCalendarFeed>(q => q.Secret == Secret)
            .RespondWith(Result.Ok("BEGIN:VCALENDAR\r\nEND:VCALENDAR\r\n"));

        var response = await site.CreateClient().GetAsync($"/api/calendar/{Secret}.ics");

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
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("BEGIN:VCALENDAR\r\nEND:VCALENDAR\r\n");
    }

    [Test]
    public async Task An_address_with_no_such_feed_is_a_404_problem_that_is_not_stored_does_not_repeat_the_secret_and_sends_no_referrer()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReadCalendarFeed>(q => q.Secret == Secret)
            .RespondWith(Result.Fail<string>(new NoSuchCalendarFeed()));

        var response = await site.CreateClient().GetAsync($"/api/calendar/{Secret}.ics");

        await ExpectProblem(response, 404, "no-such-calendar-feed");
        await Assert.That(response.Headers.CacheControl?.NoStore).IsTrue();
        await Assert
            .That(response.Headers.GetValues("Referrer-Policy"))
            .IsEquivalentTo(["no-referrer"]);
        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).DoesNotContain(Secret);
        await Assert
            .That(JsonDocument.Parse(body).RootElement.GetProperty("instance").GetString())
            .IsEqualTo("/api/calendar");
    }

    [Test]
    [Arguments("")]
    [Arguments(".ical")]
    public async Task The_address_with_a_different_extension_or_none_is_not_the_feed_and_asks_nothing_of_the_feed(
        string extension
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().GetAsync($"/api/calendar/{Secret}{extension}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_owner_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_owner_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_feed(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await ExpectProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() => ["Get", "TurnOn", "Replace", "TurnOff"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "Get" => new HttpRequestMessage(HttpMethod.Get, Root),
            "TurnOn" => new HttpRequestMessage(HttpMethod.Post, Root),
            "Replace" => new HttpRequestMessage(HttpMethod.Post, $"{Root}/replacement"),
            "TurnOff" => new HttpRequestMessage(HttpMethod.Delete, Root),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };

    private static async Task ExpectProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
    }
}
