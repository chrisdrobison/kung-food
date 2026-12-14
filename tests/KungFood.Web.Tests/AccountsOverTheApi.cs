using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Contracts;

namespace KungFood.Web.Tests;

// The account endpoints that answer from the bus alone (EdgeOnlySite); the passkey ceremonies are tested over the real API in KungFood.Integration.Tests/Passkeys.
// Registering finishes only after a passkey attestation, which this host cannot make, so the refusals after it are not tested at this edge.
public class AccountsOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();

    [Test]
    public async Task A_display_name_over_the_limit_when_a_registration_begins_is_a_400_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>(c => c.Email == "sam@example.com")
            .RespondWith(
                Result.Fail<KungFood.Domain.Accounts.Account>(new DisplayNameTooLong(100))
            );

        var response = await site.Client()
            .PostAsJsonAsync("/api/auth/register/begin", new NewAccount("sam@example.com", "S"));

        await Assert.That((int)response.StatusCode).IsEqualTo(400);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:display-name-too-long");
    }

    [Test]
    [Arguments("/api/auth/me")]
    [Arguments("/api/auth/sign-in-methods")]
    public async Task A_session_whose_account_no_longer_exists_is_a_401(string path)
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetAccount>(c => c.Id == Sam)
            .RespondWith(Result.Fail<KungFood.Domain.Accounts.Account>(new NoSuchAccount()));

        var response = await site.Client(Sam).GetAsync(path);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }
}
