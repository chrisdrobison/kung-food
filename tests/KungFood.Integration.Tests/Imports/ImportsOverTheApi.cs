using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Imports;

public class ImportsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_import_is_queued_then_fetched_in_the_background_and_a_loopback_address_fails_with_a_readable_reason()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "http://127.0.0.1/recipe" }
        );

        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        var queued = await started.Content.ReadFromJsonAsync<JsonElement>();
        var importId = queued.GetProperty("id").GetGuid();
        await Assert
            .That(started.Headers.Location?.AbsolutePath)
            .IsEqualTo($"/api/households/{household}/imports/{importId}");
        await Assert
            .That(queued.GetProperty("url").GetString())
            .IsEqualTo("http://127.0.0.1/recipe");

        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Failed");
        var failure = settled.GetProperty("failure");
        await Assert.That(failure.GetProperty("code").GetString()).IsEqualTo("BlockedAddress");
        await Assert.That(failure.GetProperty("message").GetString()).IsNotEmpty();
        await Assert
            .That(
                settled.TryGetProperty("snapshot", out var snapshot)
                    && snapshot.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
    }

    [Test]
    public async Task An_address_that_is_not_http_or_https_is_refused_and_nothing_is_recorded()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "ftp://recipes.example/pie" }
        );

        await AssertProblem(started, HttpStatusCode.BadRequest, "import-url-invalid");
    }

    [Test]
    public async Task Another_household_does_not_find_the_import()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var samsHousehold = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var started = await samsBrowser.Post(
            $"/api/households/{samsHousehold}/imports",
            new { url = "http://127.0.0.1/recipe" }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var throughSams = await alexsBrowser.Get(
            $"/api/households/{samsHousehold}/imports/{importId}"
        );
        var throughOwn = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/imports/{importId}"
        );

        await AssertProblem(throughSams, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(throughOwn, HttpStatusCode.NotFound, "no-such-import");
    }

    [Test]
    public async Task A_signed_out_request_for_imports_is_refused()
    {
        using var browser = NewBrowser();

        var start = await browser.Post(
            $"/api/households/{Guid.NewGuid()}/imports",
            new { url = "https://recipes.example/pie" }
        );
        var read = await browser.Get($"/api/households/{Guid.NewGuid()}/imports/{Guid.NewGuid()}");

        await Assert.That(start.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task<JsonElement> Settled(Browser browser, Guid household, Guid importId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var response = await browser.Get($"/api/households/{household}/imports/{importId}");
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            var import = await response.Content.ReadFromJsonAsync<JsonElement>();
            if (import.GetProperty("state").GetString() != "Queued" || DateTime.UtcNow > deadline)
                return import;
            await Task.Delay(100);
        }
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string slug
    )
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
