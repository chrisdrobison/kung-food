using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Web.Auth;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The password endpoints and what they answer for each refusal; the rules behind them are tested on Postgres, and real hashing, the
/// session and the lock end to end in KungFood.Integration.Tests/Passwords.
/// </summary>
public class PasswordsOverTheApi
{
    private const string Right = "correct horse battery";
    private static readonly Guid Sam = Guid.NewGuid();

    [Test]
    public async Task Registering_with_a_password_stores_only_a_hash_and_signs_the_account_in()
    {
        using var site = new EdgeOnlySite();
        var account = new Account(Sam, "sam@example.com", "Sam");
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true).RespondWith(Result.Ok(account));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>(_ => true)
            .RespondWith(Result.Ok());

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", Right)
            );

        var sent = FindSent<RegisterAccountWithPassword>(site).Single();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith("kf.session=")))
            .IsTrue();
        await Assert.That(sent.PasswordHash).IsNotEqualTo(Right);
        await Assert.That(GetPasswordSecrets(site).Matches(sent.PasswordHash, Right)).IsTrue();
    }

    [Test]
    [Arguments(11)]
    [Arguments(129)]
    public async Task Registering_with_a_password_out_of_bounds_is_a_400_and_stores_nothing(
        int length
    )
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", new string('a', length))
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("password-invalid"));
        await Assert.That(FindSent<RegisterAccountWithPassword>(site)).IsEmpty();
    }

    [Test]
    public async Task Registering_with_an_email_already_taken_is_a_409_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Fail<Account>(new EmailTaken()));

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", Right)
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("email-taken"));
        await Assert.That(FindSent<RegisterAccountWithPassword>(site)).IsEmpty();
    }

    [Test]
    public async Task Signing_in_with_the_right_password_is_a_200_with_a_session()
    {
        using var site = new EdgeOnlySite();
        StubStoredPassword(site, Right);
        site.Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(c => c.Correct)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<GetAccount>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));

        var response = await SignIn(site, Right);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith("kf.session=")))
            .IsTrue();
    }

    [Test]
    public async Task A_wrong_password_is_a_401_that_counts_and_gives_no_session()
    {
        using var site = new EdgeOnlySite();
        StubStoredPassword(site, Right);
        site.Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(c => !c.Correct)
            .RespondWith(Result.Ok());

        var response = await SignIn(site, "some other password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("sign-in-failed"));
        await Assert.That(response.Headers.Contains("Set-Cookie")).IsFalse();
        await Assert.That(FindSent<RecordPasswordAttempt>(site).Single().Correct).IsFalse();
    }

    [Test]
    public async Task An_email_with_no_password_to_check_is_the_same_401()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<FindPasswordHashByEmail>(_ => true)
            .RespondWith(Result.Fail<PasswordToCheck>(new NoPassword()));

        var response = await SignIn(site, Right);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("sign-in-failed"));
        await Assert.That(FindSent<RecordPasswordAttempt>(site)).IsEmpty();
    }

    [Test]
    public async Task A_locked_account_is_a_429_whether_the_lock_was_already_there_or_this_attempt_made_it()
    {
        using var already = new EdgeOnlySite();
        already
            .Bus.WhenInvokedMessageOf<FindPasswordHashByEmail>(_ => true)
            .RespondWith(Result.Fail<PasswordToCheck>(new PasswordLocked()));
        using var justNow = new EdgeOnlySite();
        StubStoredPassword(justNow, Right);
        justNow
            .Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(_ => true)
            .RespondWith(Result.Fail(new PasswordLocked()));

        var first = await SignIn(already, Right);
        var second = await SignIn(justNow, "some other password");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert
            .That(await ReadProblemTypeAsync(second))
            .IsEqualTo(BuildProblemUrn("password-locked"));
        await Assert.That(second.Headers.Contains("Set-Cookie")).IsFalse();
    }

    [Test]
    public async Task Setting_a_first_password_sends_its_hash_for_the_signed_in_account_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<FindPasswordHashByAccount>(_ => true)
            .RespondWith(Result.Fail<PasswordToCheck>(new NoPassword()));
        site.Bus.WhenInvokedMessageOf<SetPasswordHash>(_ => true).RespondWith(Result.Ok());

        var response = await PutPasswordAsync(site, new PasswordChange(null, Right));

        var sent = FindSent<SetPasswordHash>(site).Single();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(sent.AccountId).IsEqualTo(Sam);
        await Assert.That(GetPasswordSecrets(site).Matches(sent.PasswordHash, Right)).IsTrue();
    }

    [Test]
    public async Task Changing_a_password_with_the_right_current_one_is_a_204()
    {
        using var site = new EdgeOnlySite();
        StubStoredPassword(site, Right, own: true);
        site.Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(c => c.Correct)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<SetPasswordHash>(_ => true).RespondWith(Result.Ok());

        var response = await PutPasswordAsync(
            site,
            new PasswordChange(Right, "another long password")
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Changing_a_password_with_a_wrong_current_one_is_a_403_that_counts_and_sets_nothing()
    {
        using var site = new EdgeOnlySite();
        StubStoredPassword(site, Right, own: true);
        site.Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(c => !c.Correct)
            .RespondWith(Result.Ok());

        var response = await PutPasswordAsync(
            site,
            new PasswordChange("not the one", "another long password")
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("current-password-wrong"));
        await Assert.That(FindSent<SetPasswordHash>(site)).IsEmpty();
    }

    [Test]
    public async Task Changing_a_locked_password_is_a_429_and_sets_nothing()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<FindPasswordHashByAccount>(_ => true)
            .RespondWith(Result.Fail<PasswordToCheck>(new PasswordLocked()));

        var response = await PutPasswordAsync(
            site,
            new PasswordChange(Right, "another long password")
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(FindSent<SetPasswordHash>(site)).IsEmpty();
    }

    [Test]
    [Arguments(11)]
    [Arguments(129)]
    public async Task A_new_password_out_of_bounds_is_a_400_before_anything_is_asked(int length)
    {
        using var site = new EdgeOnlySite();

        var response = await PutPasswordAsync(
            site,
            new PasswordChange(null, new string('a', length))
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("password-invalid"));
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task Setting_a_password_with_nobody_signed_in_is_a_401_and_sends_nothing()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient()
            .PutAsJsonAsync("/api/auth/password", new PasswordChange(null, Right));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task Removing_the_password_sends_the_signed_in_accounts_own_id_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<RemovePassword>(c => c.AccountId == Sam)
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync("/api/auth/password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Removing_a_password_the_account_does_not_have_is_a_404_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<RemovePassword>(_ => true)
            .RespondWith(Result.Fail(new NoPassword()));

        var response = await site.CreateClient(Sam).DeleteAsync("/api/auth/password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("no-password"));
    }

    [Test]
    public async Task Removing_the_only_way_to_sign_in_is_a_409_with_its_problem()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<RemovePassword>(_ => true)
            .RespondWith(Result.Fail(new LastSignInMethod()));

        var response = await site.CreateClient(Sam).DeleteAsync("/api/auth/password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(await ReadProblemTypeAsync(response))
            .IsEqualTo(BuildProblemUrn("last-sign-in-method"));
    }

    [Test]
    public async Task Removing_a_password_with_nobody_signed_in_is_a_401_and_sends_nothing()
    {
        using var site = new EdgeOnlySite();

        var response = await site.CreateClient().DeleteAsync("/api/auth/password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task The_sign_in_methods_say_whether_there_is_a_password()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetAccount>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));
        site.Bus.WhenInvokedMessageOf<ListPasskeys>(_ => true)
            .RespondWith(Result.Ok<IReadOnlyList<Passkey>>([]));
        site.Bus.WhenInvokedMessageOf<ListExternalLogins>(_ => true)
            .RespondWith(Result.Ok<IReadOnlyList<ExternalLogin>>([]));
        site.Bus.WhenInvokedMessageOf<HasPassword>(_ => true).RespondWith(Result.Ok(true));

        var response = await site.CreateClient(Sam).GetAsync("/api/auth/sign-in-methods");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("password").GetBoolean()).IsTrue();
    }

    private static IEnumerable<T> FindSent<T>(EdgeOnlySite site) =>
        site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>();

    private static PasswordHashing GetPasswordSecrets(EdgeOnlySite site) =>
        site.Services.GetRequiredService<PasswordHashing>();

    private static string BuildProblemUrn(string slug) => $"urn:kungfood:problem:{slug}";

    private static async Task<string?> ReadProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString();

    private static void StubStoredPassword(EdgeOnlySite site, string password, bool own = false)
    {
        var found = Result.Ok(new PasswordToCheck(Sam, GetPasswordSecrets(site).Hash(password)));
        if (own)
            site.Bus.WhenInvokedMessageOf<FindPasswordHashByAccount>(_ => true).RespondWith(found);
        else
            site.Bus.WhenInvokedMessageOf<FindPasswordHashByEmail>(_ => true).RespondWith(found);
    }

    private static Task<HttpResponseMessage> SignIn(EdgeOnlySite site, string password) =>
        site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/sign-in/password",
                new PasswordCredentials("sam@example.com", password)
            );

    private static Task<HttpResponseMessage> PutPasswordAsync(
        EdgeOnlySite site,
        PasswordChange change
    ) => site.CreateClient(Sam).PutAsJsonAsync("/api/auth/password", change);
}
