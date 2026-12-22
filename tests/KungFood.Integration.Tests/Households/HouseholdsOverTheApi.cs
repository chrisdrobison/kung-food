using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Households;

public class HouseholdsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Signing_in_again_finds_the_same_household_and_starts_no_other()
    {
        var passkey = new SoftwareAuthenticator();
        using var firstVisit = CreateBrowser();
        var sam = await Register(firstVisit, passkey, "Sam");
        var first = (await GetHouseholdsAsync(firstVisit)).Single();
        await firstVisit.Post("/api/auth/sign-out");

        using var secondVisit = CreateBrowser();
        await SignIn(secondVisit, passkey);
        var second = await GetHouseholdsAsync(secondVisit);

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
    public async Task A_registration_refused_after_the_email_was_taken_leaves_no_household_without_a_member_or_account_without_one()
    {
        var run = Guid.NewGuid().ToString("N");
        var email = $"sam.{run}@example.com";
        using var first = CreateBrowser();
        using var second = CreateBrowser();
        var firstPasskey = new SoftwareAuthenticator();
        var secondPasskey = new SoftwareAuthenticator();
        var firstOptions = await BeginRegistration(first, email, $"First {run}");
        var secondOptions = await BeginRegistration(second, email, $"Second {run}");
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
                    "SELECT count(*) FROM \"Households\" WHERE \"Name\" LIKE @name",
                    ("name", $"%{run}%")
                )
            )
            .IsEqualTo(1);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Households\" h WHERE h.\"Name\" LIKE @name AND NOT EXISTS (SELECT 1 FROM \"HouseholdMembers\" m WHERE m.\"HouseholdId\" = h.\"Id\")",
                    ("name", $"%{run}%")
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

    private static async Task<List<HouseholdBody>> GetHouseholdsAsync(Browser browser)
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

    private Browser CreateBrowser() => new(System.App.GetEndpoint("web", "http"));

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
