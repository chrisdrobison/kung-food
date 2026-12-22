using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Contracts;

namespace KungFood.Web.Tests;

/// <summary>
/// The account endpoints that answer from the bus alone (EdgeOnlySite); the passkey ceremonies are tested over the real API in
/// KungFood.Integration.Tests/Passkeys. Registering finishes only after a passkey attestation, which this host cannot make, so the refusals
/// after it are not tested at this edge.
/// </summary>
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

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/begin",
                new PasskeyRegistration("sam@example.com", "S")
            );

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

        var response = await site.CreateClient(Sam).GetAsync(path);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Me_says_whether_the_signed_in_account_is_an_instance_admin()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetAccount>(c => c.Id == Sam)
            .RespondWith(
                Result.Ok(new KungFood.Domain.Accounts.Account(Sam, "sam@example.com", "Sam"))
            );
        site.MakeInstanceAdmin(Sam);

        var response = await site.CreateClient(Sam).GetAsync("/api/auth/me");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("isInstanceAdmin").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task Unlinking_a_login_sends_the_signed_in_accounts_own_id_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<UnlinkExternalLogin>(c =>
                c.AccountId == Sam && c.Provider == "google" && c.Subject == "sub-1"
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .DeleteAsync("/api/auth/external-logins/google/sub-1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Unlinking_with_nobody_signed_in_is_a_401_and_sends_nothing()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient()
            .DeleteAsync("/api/auth/external-logins/google/sub-1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Unlinking_a_login_the_account_does_not_have_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<UnlinkExternalLogin>(_ => true)
            .RespondWith(Result.Fail(new NoSuchExternalLogin()));

        var response = await site.CreateClient(Sam)
            .DeleteAsync("/api/auth/external-logins/google/sub-1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-external-login");
    }

    [Test]
    public async Task Unlinking_the_only_way_to_sign_in_is_a_409_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<UnlinkExternalLogin>(_ => true)
            .RespondWith(Result.Fail(new LastSignInMethod()));

        var response = await site.CreateClient(Sam)
            .DeleteAsync("/api/auth/external-logins/google/sub-1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:last-sign-in-method");
    }
}
