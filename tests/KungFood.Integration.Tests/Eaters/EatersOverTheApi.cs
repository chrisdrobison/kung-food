using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Eaters;

public class EatersOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_child_added_to_the_household_appears_without_an_account()
    {
        var child = $"Robin {Guid.NewGuid():N}";
        using var browser = CreateBrowser();
        await Register(browser, "Sam Cook");
        var household = await GetHouseholdIdAsync(browser);

        var added = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = child, dietaryFlags = new[] { "NutFree", "Vegetarian" } }
        );
        var listed = await GetEatersAsync(browser, household);

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var robin = (await added.Content.ReadFromJsonAsync<EaterBody>())!;
        await Assert.That(listed.Select(e => e.Name)).IsEquivalentTo(["Sam Cook", child]);
        await Assert
            .That(listed.Single(e => e.Id == robin.Id).DietaryFlags)
            .IsEquivalentTo(["Vegetarian", "NutFree"]);
        await Assert
            .That(
                await Count($"SELECT count(*) FROM \"Accounts\" WHERE \"DisplayName\" = '{child}'")
            )
            .IsEqualTo(0);
    }

    private static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private static async Task<List<EaterBody>> GetEatersAsync(Browser browser, Guid household)
    {
        var response = await browser.Get($"/api/households/{household}/eaters");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<EaterBody>>())!;
    }

    private async Task<long> Count(string sql)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private Browser CreateBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task<AccountBody> Register(Browser browser, string displayName)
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
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }
}
