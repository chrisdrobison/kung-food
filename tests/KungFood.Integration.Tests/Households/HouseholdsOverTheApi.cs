using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Households;

public class HouseholdsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_first_time_user_who_finishes_signing_up_owns_a_new_household()
    {
        using var browser = NewBrowser();
        var sam = await Register(browser, new SoftwareAuthenticator(), "Sam Cook");

        var households = await Households(browser);

        var household = households.Single();
        await Assert.That(household.Name).IsEqualTo("Sam Cook's household");
        await Assert.That(household.Role).IsEqualTo("Owner");
        await Assert
            .That(household.Members)
            .IsEquivalentTo([new MemberBody(sam.Id, "Sam Cook", "Owner")]);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @id AND \"AccountId\" = @account AND \"Role\" = 'Owner'",
                    ("id", household.Id),
                    ("account", sam.Id)
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Signing_in_again_finds_the_same_household_and_starts_no_other()
    {
        var passkey = new SoftwareAuthenticator();
        using var firstVisit = NewBrowser();
        var sam = await Register(firstVisit, passkey, "Sam");
        var first = (await Households(firstVisit)).Single();
        await firstVisit.Post("/api/auth/sign-out");

        using var secondVisit = NewBrowser();
        await SignIn(secondVisit, passkey);
        var second = await Households(secondVisit);

        await Assert.That(second.Select(h => h.Id)).IsEquivalentTo([first.Id]);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"HouseholdMembers\" WHERE \"AccountId\" = @account",
                    ("account", sam.Id)
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task One_account_cannot_see_the_household_of_another()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, new SoftwareAuthenticator(), "Sam");
        await Register(alexsBrowser, new SoftwareAuthenticator(), "Alex");
        var samsHousehold = (await Households(samsBrowser)).Single();
        var alexsHousehold = (await Households(alexsBrowser)).Single();

        var samsList = await Households(samsBrowser);
        var alexsList = await Households(alexsBrowser);
        var samReadsAlexs = await samsBrowser.Get($"/api/households/{alexsHousehold.Id}");
        var alexReadsSams = await alexsBrowser.Get($"/api/households/{samsHousehold.Id}");
        var samReadsMissing = await samsBrowser.Get($"/api/households/{Guid.NewGuid()}");

        await Assert.That(samsHousehold.Id).IsNotEqualTo(alexsHousehold.Id);
        await Assert.That(samsList.Select(h => h.Id)).IsEquivalentTo([samsHousehold.Id]);
        await Assert.That(alexsList.Select(h => h.Id)).IsEquivalentTo([alexsHousehold.Id]);
        await Assert.That(samReadsAlexs.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(alexReadsSams.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await AssertNoSuchHousehold(samReadsAlexs);
        await AssertNoSuchHousehold(samReadsMissing);
        await Assert
            .That((await samReadsAlexs.Content.ReadAsStringAsync()).Contains("Alex"))
            .IsFalse();
    }

    [Test]
    public async Task A_household_that_does_not_exist_is_refused_exactly_as_one_the_caller_is_not_in()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, new SoftwareAuthenticator(), "Sam");
        await Register(alexsBrowser, new SoftwareAuthenticator(), "Alex");
        var alexsHousehold = (await Households(alexsBrowser)).Single();

        var notMember = await samsBrowser.Get($"/api/households/{alexsHousehold.Id}");
        var missing = await samsBrowser.Get($"/api/households/{Guid.NewGuid()}");

        var notMemberProblem = await notMember.Content.ReadFromJsonAsync<JsonElement>();
        var missingProblem = await missing.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(missing.StatusCode).IsEqualTo(notMember.StatusCode);
        await Assert
            .That(missing.Content.Headers.ContentType?.ToString())
            .IsEqualTo(notMember.Content.Headers.ContentType?.ToString());
        foreach (var member in new[] { "type", "title", "status", "detail" })
            await Assert
                .That(missingProblem.GetProperty(member).ToString())
                .IsEqualTo(notMemberProblem.GetProperty(member).ToString());
    }

    [Test]
    public async Task A_member_reads_their_own_household_by_id()
    {
        using var browser = NewBrowser();
        await Register(browser, new SoftwareAuthenticator(), "Sam");
        var listed = (await Households(browser)).Single();

        var read = await browser.Get($"/api/households/{listed.Id}");

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await read.Content.ReadFromJsonAsync<HouseholdBody>();
        await Assert.That(body!.Id).IsEqualTo(listed.Id);
        await Assert.That(body.Name).IsEqualTo(listed.Name);
        await Assert.That(body.Role).IsEqualTo("Owner");
        await Assert.That(body.Members).IsEquivalentTo(listed.Members);
    }

    [Test]
    public async Task A_signed_out_request_for_households_is_refused()
    {
        using var browser = NewBrowser();

        var list = await browser.Get("/api/households");
        var read = await browser.Get($"/api/households/{Guid.NewGuid()}");

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_registration_refused_after_the_email_was_taken_leaves_no_household_without_a_member_or_account_without_one()
    {
        var email = $"sam.{Guid.NewGuid():N}@example.com";
        using var first = NewBrowser();
        using var second = NewBrowser();
        var firstPasskey = new SoftwareAuthenticator();
        var secondPasskey = new SoftwareAuthenticator();
        var firstOptions = await BeginRegistration(first, email, "First");
        var secondOptions = await BeginRegistration(second, email, "Second");
        await first.Post(
            "/api/auth/register/finish",
            firstPasskey.Register(firstOptions, first.Origin)
        );

        var secondFinish = await second.Post(
            "/api/auth/register/finish",
            secondPasskey.Register(secondOptions, second.Origin)
        );

        await Assert.That(secondFinish.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Households\" h WHERE NOT EXISTS (SELECT 1 FROM \"HouseholdMembers\" m WHERE m.\"HouseholdId\" = h.\"Id\")"
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await Count(
                    $"SELECT count(*) FROM \"Accounts\" a WHERE a.\"Email\" = '{email}' AND NOT EXISTS (SELECT 1 FROM \"HouseholdMembers\" m WHERE m.\"AccountId\" = a.\"Id\")"
                )
            )
            .IsEqualTo(0);
    }

    private static async Task AssertNoSuchHousehold(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(404);
    }

    private static async Task<List<HouseholdBody>> Households(Browser browser)
    {
        var response = await browser.Get("/api/households");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!;
    }

    private async Task<long> Count(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task<string> BeginRegistration(
        Browser browser,
        string email,
        string displayName
    )
    {
        var begin = await browser.Post("/api/auth/register/begin", new { email, displayName });
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await begin.Content.ReadAsStringAsync();
    }

    private static async Task<AccountBody> Register(
        Browser browser,
        SoftwareAuthenticator passkey,
        string displayName
    )
    {
        var options = await BeginRegistration(
            browser,
            $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
            displayName
        );
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(options, browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private static async Task SignIn(Browser browser, SoftwareAuthenticator passkey)
    {
        var begin = await browser.Post("/api/auth/sign-in/begin");
        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
