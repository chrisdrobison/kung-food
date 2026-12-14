using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
        using var browser = NewBrowser();
        var sam = await Register(browser, "Sam Cook");
        var household = await HouseholdOf(browser);

        var added = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = "Robin", dietaryFlags = new[] { "NutFree", "Vegetarian" } }
        );
        var listed = await Eaters(browser, household);

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var robin = (await added.Content.ReadFromJsonAsync<EaterBody>())!;
        await Assert
            .That(added.Headers.Location?.AbsolutePath)
            .IsEqualTo($"/api/households/{household}/eaters/{robin.Id}");
        await Assert.That(robin.HasLogin).IsFalse();
        await Assert.That(listed.Select(e => e.Name)).IsEquivalentTo(["Sam Cook", "Robin"]);
        await Assert
            .That(listed.Single(e => e.Id == robin.Id).DietaryFlags)
            .IsEquivalentTo(["Vegetarian", "NutFree"]);
        await Assert
            .That(await Count("SELECT count(*) FROM \"Accounts\" WHERE \"DisplayName\" = 'Robin'"))
            .IsEqualTo(0);
        await Assert.That(listed.Single(e => e.Id == sam.Id).HasLogin).IsTrue();
    }

    [Test]
    public async Task Removing_an_eater_answers_204()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var robin = await Add(browser, household, "Robin", "NutFree");

        var removed = await browser.Delete($"/api/households/{household}/eaters/{robin.Id}");

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_member_cannot_be_renamed_or_removed_as_an_eater()
    {
        using var browser = NewBrowser();
        var sam = await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var renamed = await browser.Put(
            $"/api/households/{household}/eaters/{sam.Id}",
            new { name = "Someone else", dietaryFlags = Array.Empty<string>() }
        );
        var removed = await browser.Delete($"/api/households/{household}/eaters/{sam.Id}");

        await AssertProblem(renamed, HttpStatusCode.Conflict, "eater-is-a-member");
        await AssertProblem(removed, HttpStatusCode.Conflict, "eater-is-a-member");
    }

    [Test]
    public async Task A_dietary_flag_nobody_defined_is_a_400_and_adds_nobody()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var unknownFlag = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name = "Robin", dietaryFlags = new[] { "Sugarless" } }
        );

        await Assert.That(unknownFlag.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That((await Eaters(browser, household)).Count).IsEqualTo(1);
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

    private static async Task<List<EaterBody>> Eaters(Browser browser, Guid household)
    {
        var response = await browser.Get($"/api/households/{household}/eaters");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<EaterBody>>())!;
    }

    private static async Task<EaterBody> Add(
        Browser browser,
        Guid household,
        string name,
        params string[] flags
    )
    {
        var response = await browser.Post(
            $"/api/households/{household}/eaters",
            new { name, dietaryFlags = flags }
        );
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<EaterBody>())!;
    }

    private async Task<long> Count(string sql) => Convert.ToInt64(await Scalar(sql));

    private async Task<object?> Scalar(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return await command.ExecuteScalarAsync();
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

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
