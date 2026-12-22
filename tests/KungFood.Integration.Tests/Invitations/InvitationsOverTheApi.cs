using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Invitations;

public class InvitationsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_person_who_accepts_an_invitation_made_over_the_api_becomes_a_member()
    {
        using var samsBrowser = CreateBrowser();
        using var alexsBrowser = CreateBrowser();
        var sam = await Register(samsBrowser, "Sam");
        var alex = await Register(alexsBrowser, "Alex");
        var household = await GetHouseholdIdAsync(samsBrowser);
        var before = DateTimeOffset.UtcNow;
        var invitation = await Invite(samsBrowser, household);

        var accepted = await alexsBrowser.Post(
            "/api/invitations/accept",
            new { token = invitation.Token }
        );

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = (await accepted.Content.ReadFromJsonAsync<HouseholdBody>())!;
        await Assert.That(body.Id).IsEqualTo(household);
        await Assert.That(body.Role).IsEqualTo("Member");
        await Assert
            .That(body.Members)
            .IsEquivalentTo([
                new MemberBody(sam.Id, "Sam", "Owner"),
                new MemberBody(alex.Id, "Alex", "Member"),
            ]);
        await Assert.That(invitation.ExpiresAt).IsGreaterThan(before.AddDays(7).AddMinutes(-1));
        await Assert
            .That(invitation.ExpiresAt)
            .IsLessThan(DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
    }

    [Test]
    public async Task Only_the_hash_of_the_token_is_stored_and_a_used_invitation_records_who_used_it()
    {
        using var samsBrowser = CreateBrowser();
        using var alexsBrowser = CreateBrowser();
        await Register(samsBrowser, "Sam");
        var alex = await Register(alexsBrowser, "Alex");
        var invitation = await Invite(samsBrowser, await GetHouseholdIdAsync(samsBrowser));
        await alexsBrowser.Post("/api/invitations/accept", new { token = invitation.Token });

        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(invitation.Token));
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Invitations\" WHERE \"Id\" = @id AND \"TokenHash\" = @hash AND \"UsedBy\" = @alex AND \"UsedAt\" IS NOT NULL",
                    ("id", invitation.Id),
                    ("hash", hash),
                    ("alex", alex.Id)
                )
            )
            .IsEqualTo(1);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Invitations\" WHERE length(\"TokenHash\") = 32 AND \"Id\" = @id",
                    ("id", invitation.Id)
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Two_people_accepting_at_once_cannot_both_get_in()
    {
        using var samsBrowser = CreateBrowser();
        await Register(samsBrowser, "Sam");
        var household = await GetHouseholdIdAsync(samsBrowser);

        for (var round = 0; round < 3; round++)
        {
            var invitation = await Invite(samsBrowser, household);
            var browsers = Enumerable.Range(0, 8).Select(_ => CreateBrowser()).ToList();
            try
            {
                foreach (var (browser, index) in browsers.Select((b, i) => (b, i)))
                    await Register(browser, $"Guest {round}-{index}");
                var before = await Count(
                    "SELECT count(*) FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household",
                    ("household", household)
                );

                var responses = await Task.WhenAll(
                    browsers.Select(b =>
                        b.Post("/api/invitations/accept", new { token = invitation.Token })
                    )
                );

                await Assert
                    .That(responses.Count(r => r.StatusCode == HttpStatusCode.OK))
                    .IsEqualTo(1);
                await Assert
                    .That(responses.Count(r => r.StatusCode == HttpStatusCode.NotFound))
                    .IsEqualTo(7);
                await Assert
                    .That(
                        await Count(
                            "SELECT count(*) FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household",
                            ("household", household)
                        )
                    )
                    .IsEqualTo(before + 1);
            }
            finally
            {
                foreach (var browser in browsers)
                    browser.Dispose();
            }
        }
    }

    private static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private static async Task<InvitationBody> Invite(Browser browser, Guid household)
    {
        var response = await browser.Post($"/api/households/{household}/invitations");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<InvitationBody>())!;
    }

    private async Task<long> Count(string sql, params (string Name, object Value)[] parameters) =>
        Convert.ToInt64(await QueryScalarAsync(sql, parameters));

    private async Task<object?> QueryScalarAsync(
        string sql,
        params (string Name, object Value)[] parameters
    )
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
