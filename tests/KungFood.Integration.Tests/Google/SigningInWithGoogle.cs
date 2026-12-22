using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;
using Npgsql;

namespace KungFood.Integration.Tests.Google;

/// <summary>Google sign-in over the real API with a stand-in provider.</summary>
public class SigningInWithGoogle
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_server_says_google_is_available()
    {
        using var browser = CreateBrowser();

        var providers = await browser.Get("/api/auth/providers");

        await Assert.That(providers.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await providers.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("google")
                    .GetBoolean()
            )
            .IsTrue();
    }

    [Test]
    public async Task The_challenge_goes_to_the_provider_with_a_code_flow_pkce_state_and_nonce()
    {
        using var browser = CreateBrowser();

        var location = await GoogleFlow.Begin(browser, "/api/auth/google/sign-in");

        var query = HttpUtility.ParseQueryString(location.Query);
        await Assert.That(location.AbsoluteUri).StartsWith($"{System.Google.Authority}/authorize");
        await Assert.That(query["response_type"]).IsEqualTo("code");
        await Assert.That(query["client_id"]).IsEqualTo(StandInGoogle.ClientId);
        await Assert.That(query["code_challenge_method"]).IsEqualTo("S256");
        await Assert.That(query["code_challenge"]).IsNotEmpty();
        await Assert.That(query["state"]).IsNotEmpty();
        await Assert.That(query["nonce"]).IsNotEmpty();
        await Assert.That(query["scope"]).IsEqualTo("openid profile email");
        await Assert
            .That(query["redirect_uri"])
            .IsEqualTo($"{browser.Origin}/api/auth/google/callback");
        await Assert
            .That(browser.Cookies.Keys.Any(k => k.StartsWith("kf.google.correlation")))
            .IsTrue();
    }

    [Test]
    public async Task A_new_visitor_signs_in_with_google_and_gets_an_account_a_household_and_a_session()
    {
        using var browser = CreateBrowser();
        var alex = System.Google.CreatePerson();

        var finished = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            alex
        );
        var me = await browser.Get("/api/auth/me");
        var households = await browser.Get("/api/households");

        await Assert.That(finished.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(finished.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var account = (await me.Content.ReadFromJsonAsync<AccountBody>())!;
        await Assert.That(account.Email).IsEqualTo(alex.Email);
        await Assert.That(account.DisplayName).IsEqualTo("Alex Baker");
        var household = (
            await households.Content.ReadFromJsonAsync<List<HouseholdBody>>()
        )!.Single();
        await Assert.That(household.Name).IsEqualTo("Alex Baker's household");
        await Assert.That(household.Role).IsEqualTo("Owner");
        await Assert.That(browser.Cookies.Keys).Contains("kf.session");
        await Assert.That(browser.Cookies.Keys).DoesNotContain("kf.external");
    }

    [Test]
    public async Task The_session_cookie_is_the_same_one_a_passkey_sign_in_sets()
    {
        using var browser = CreateBrowser();

        await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            System.Google.CreatePerson()
        );

        await Assert.That(browser.Cookies.Keys).Contains("kf.session");
    }

    [Test]
    public async Task A_returning_visitor_signs_in_to_the_same_account_and_starts_no_second_household()
    {
        var alex = System.Google.CreatePerson();
        using var first = CreateBrowser();
        await GoogleFlow.Run(first, System.Google, "/api/auth/google/sign-in", alex);
        var created = (
            await (await first.Get("/api/auth/me")).Content.ReadFromJsonAsync<AccountBody>()
        )!;
        await first.Post("/api/auth/sign-out");

        using var second = CreateBrowser();
        await GoogleFlow.Run(second, System.Google, "/api/auth/google/sign-in", alex);
        var returned = (
            await (await second.Get("/api/auth/me")).Content.ReadFromJsonAsync<AccountBody>()
        )!;
        var households = (
            await (await second.Get("/api/households")).Content.ReadFromJsonAsync<
                List<HouseholdBody>
            >()
        )!;

        await Assert.That(returned).IsEqualTo(created);
        await Assert.That(households).HasSingleItem();
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\" WHERE \"Email\" = @e",
                    ("e", alex.Email)
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_passkey_account_that_links_google_signs_in_to_the_same_account_with_either_method()
    {
        var passkey = new SoftwareAuthenticator();
        var (account, signedIn) = await CreatePasskeyAccountAsync(passkey);
        var alex = System.Google.CreatePerson();

        var linked = await GoogleFlow.Run(signedIn, System.Google, "/api/auth/google/link", alex);
        using var viaGoogle = CreateBrowser();
        await GoogleFlow.Run(viaGoogle, System.Google, "/api/auth/google/sign-in", alex);
        var googleMe = (
            await (await viaGoogle.Get("/api/auth/me")).Content.ReadFromJsonAsync<AccountBody>()
        )!;
        using var web = new Browser(System.App.GetEndpoint("web", "http"));
        var options = await (await web.Post("/api/auth/sign-in/begin")).Content.ReadAsStringAsync();
        var finish = await web.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, web.Origin)
        );
        var passkeyMe = (await finish.Content.ReadFromJsonAsync<AccountBody>())!;

        await Assert.That(linked.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(googleMe.Id).IsEqualTo(account.Id);
        await Assert.That(passkeyMe.Id).IsEqualTo(account.Id);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\"  WHERE \"Id\" = @id",
                    ("id", account.Id)
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Linking_works_when_the_google_email_differs_from_the_account_email()
    {
        var (account, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var alex = System.Google.CreatePerson(emailVerified: false);

        await GoogleFlow.Run(signedIn, System.Google, "/api/auth/google/link", alex);
        using var viaGoogle = CreateBrowser();
        var finished = await GoogleFlow.Run(
            viaGoogle,
            System.Google,
            "/api/auth/google/sign-in",
            alex
        );

        await Assert.That(finished.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert
            .That(
                (
                    await (
                        await viaGoogle.Get("/api/auth/me")
                    ).Content.ReadFromJsonAsync<AccountBody>()
                )!.Id
            )
            .IsEqualTo(account.Id);
    }

    [Test]
    public async Task The_sign_in_methods_list_what_an_account_has()
    {
        var (_, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var before = await GetSignInMethodsAsync(signedIn);
        await GoogleFlow.Run(
            signedIn,
            System.Google,
            "/api/auth/google/link",
            System.Google.CreatePerson()
        );
        var after = await GetSignInMethodsAsync(signedIn);
        using var googleOnly = CreateBrowser();
        await GoogleFlow.Run(
            googleOnly,
            System.Google,
            "/api/auth/google/sign-in",
            System.Google.CreatePerson()
        );
        var google = await GetSignInMethodsAsync(googleOnly);

        await Assert.That(before.GetProperty("passkeys").GetInt32()).IsEqualTo(1);
        await Assert.That(before.GetProperty("externalLogins").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(after.GetProperty("externalLogins")[0].GetProperty("provider").GetString())
            .IsEqualTo("google");
        await Assert.That(google.GetProperty("passkeys").GetInt32()).IsEqualTo(0);
        await Assert.That(google.GetProperty("externalLogins").GetArrayLength()).IsEqualTo(1);
    }

    [Test]
    public async Task A_removed_google_link_is_gone_from_the_list_and_no_longer_signs_in_to_the_account()
    {
        var (account, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var alex = System.Google.CreatePerson();
        await GoogleFlow.Run(signedIn, System.Google, "/api/auth/google/link", alex);
        var subject = (await GetSignInMethodsAsync(signedIn))
            .GetProperty("externalLogins")[0]
            .GetProperty("subject")
            .GetString();

        var removed = await signedIn.Delete(
            $"/api/auth/external-logins/google/{Uri.EscapeDataString(subject!)}"
        );
        using var viaGoogle = CreateBrowser();
        await GoogleFlow.Run(viaGoogle, System.Google, "/api/auth/google/sign-in", alex);
        var googleMe = (
            await (await viaGoogle.Get("/api/auth/me")).Content.ReadFromJsonAsync<AccountBody>()
        )!;

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(
                (await GetSignInMethodsAsync(signedIn))
                    .GetProperty("externalLogins")
                    .GetArrayLength()
            )
            .IsEqualTo(0);
        await Assert.That(googleMe.Id).IsNotEqualTo(account.Id);
    }

    [Test]
    public async Task A_google_identity_already_linked_to_another_account_cannot_be_linked_again()
    {
        var alex = System.Google.CreatePerson();
        var (_, first) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        await GoogleFlow.Run(first, System.Google, "/api/auth/google/link", alex);
        var (_, second) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());

        var refused = await GoogleFlow.Run(second, System.Google, "/api/auth/google/link", alex);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await AssertProblem(refused, "external-login-taken");
        await Assert
            .That(
                (await GetSignInMethodsAsync(second)).GetProperty("externalLogins").GetArrayLength()
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_new_visitor_whose_verified_email_belongs_to_a_passkey_account_is_refused_and_told_to_link()
    {
        var (account, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var alex = System.Google.CreatePerson(email: account.Email);
        using var browser = CreateBrowser();

        var refused = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            alex
        );
        var me = await browser.Get("/api/auth/me");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await AssertProblem(refused, "external-email-in-use");
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\" WHERE \"Email\" = @e",
                    ("e", account.Email)
                )
            )
            .IsEqualTo(1);

        await GoogleFlow.Run(signedIn, System.Google, "/api/auth/google/link", alex);
        using var afterLinking = CreateBrowser();
        await GoogleFlow.Run(afterLinking, System.Google, "/api/auth/google/sign-in", alex);
        await Assert
            .That(
                (
                    await (
                        await afterLinking.Get("/api/auth/me")
                    ).Content.ReadFromJsonAsync<AccountBody>()
                )!.Id
            )
            .IsEqualTo(account.Id);
    }

    [Test]
    public async Task An_unverified_email_creates_no_account_and_signs_nobody_in()
    {
        var alex = System.Google.CreatePerson(emailVerified: false);
        using var browser = CreateBrowser();

        var refused = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            alex
        );
        var me = await browser.Get("/api/auth/me");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(refused, "external-email-unverified");
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\" WHERE \"Email\" = @e",
                    ("e", alex.Email)
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"AccountExternalLogins\" WHERE \"Subject\" = @s",
                    ("s", alex.Subject)
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_tampered_state_is_rejected_and_nobody_is_signed_in()
    {
        var alex = System.Google.CreatePerson();
        using var browser = CreateBrowser();

        var refused = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            alex,
            callback => new Uri(Regex.Replace(callback.AbsoluteUri, "state=[^&]+", "state=forged"))
        );
        var me = await browser.Get("/api/auth/me");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(refused, "external-sign-in-failed");
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\" WHERE \"Email\" = @e",
                    ("e", alex.Email)
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_callback_answered_in_a_browser_that_never_began_the_sign_in_is_rejected()
    {
        var alex = System.Google.CreatePerson();
        using var victim = CreateBrowser();
        var authorize = await GoogleFlow.Begin(victim, "/api/auth/google/sign-in");
        using var attacker = CreateBrowser();
        var callback = await attacker.Get(
            StandInGoogle.BuildSignedInUrl(authorize, alex).ToString()
        );

        var response = await attacker.Get(callback.Headers.Location!.ToString());

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await attacker.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_callback_replayed_after_a_sign_in_is_rejected()
    {
        var alex = System.Google.CreatePerson();
        using var browser = CreateBrowser();
        var authorize = await GoogleFlow.Begin(browser, "/api/auth/google/sign-in");
        var callback = (
            await browser.Get(StandInGoogle.BuildSignedInUrl(authorize, alex).ToString())
        )
            .Headers
            .Location!;
        await browser.Get(callback.ToString());
        await browser.Post("/api/auth/sign-out");

        var replay = await browser.Get(callback.ToString());

        await Assert.That(replay.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await browser.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    [Arguments("/recipes?sort=new", "/recipes?sort=new")]
    [Arguments("https://evil.example/steal", "/")]
    [Arguments("//evil.example", "/")]
    [Arguments("/\\evil.example", "/")]
    [Arguments("javascript:alert(1)", "/")]
    [Arguments("", "/")]
    public async Task Only_a_local_return_path_is_followed_after_signing_in(
        string returnUrl,
        string expected
    )
    {
        using var browser = CreateBrowser();

        var finished = await GoogleFlow.Run(
            browser,
            System.Google,
            $"/api/auth/google/sign-in?returnUrl={Uri.EscapeDataString(returnUrl)}",
            System.Google.CreatePerson()
        );

        await Assert.That(finished.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(finished.Headers.Location!.OriginalString).IsEqualTo(expected);
    }

    [Test]
    public async Task A_non_local_return_path_is_not_followed_after_linking_either()
    {
        var (_, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());

        var finished = await GoogleFlow.Run(
            signedIn,
            System.Google,
            $"/api/auth/google/link?returnUrl={Uri.EscapeDataString("https://evil.example")}",
            System.Google.CreatePerson()
        );

        await Assert.That(finished.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task Linking_needs_a_session()
    {
        using var browser = CreateBrowser();

        var response = await browser.Get("/api/auth/google/link");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_link_begun_by_one_account_cannot_be_finished_by_another()
    {
        var alex = System.Google.CreatePerson();
        var (_, first) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var (_, second) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        var authorize = await GoogleFlow.Begin(first, "/api/auth/google/link");
        var callback = (await first.Get(StandInGoogle.BuildSignedInUrl(authorize, alex).ToString()))
            .Headers
            .Location!;
        var complete = (await first.Get(callback.ToString())).Headers.Location!;
        var cookies = second.Cookies.ToDictionary();
        cookies["kf.external"] = first.Cookies["kf.external"];
        second.SetCookies(cookies);

        var refused = await second.Get(complete.ToString());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(refused, "external-sign-in-failed");
        await Assert
            .That(
                (await GetSignInMethodsAsync(second)).GetProperty("externalLogins").GetArrayLength()
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_browser_whose_email_is_unverified_is_sent_back_to_the_sign_in_page()
    {
        using var browser = CreateBrowser(navigating: true);

        var back = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in?returnUrl=%2Fpantry",
            System.Google.CreatePerson(emailVerified: false)
        );

        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert
            .That(back.Headers.Location!.OriginalString)
            .IsEqualTo("/sign-in?problem=external-email-unverified");
        await Assert.That(browser.Cookies.Keys).DoesNotContain("kf.session");
    }

    [Test]
    public async Task A_browser_whose_email_belongs_to_a_passkey_account_is_sent_back_to_the_sign_in_page()
    {
        var (account, _) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        using var browser = CreateBrowser(navigating: true);

        var back = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            System.Google.CreatePerson(email: account.Email)
        );

        await Assert
            .That(back.Headers.Location!.OriginalString)
            .IsEqualTo("/sign-in?problem=external-email-in-use");
    }

    [Test]
    public async Task A_browser_that_fails_the_callback_is_sent_back_to_the_sign_in_page()
    {
        using var browser = CreateBrowser(navigating: true);

        var back = await GoogleFlow.Run(
            browser,
            System.Google,
            "/api/auth/google/sign-in",
            System.Google.CreatePerson(),
            callback => new Uri(Regex.Replace(callback.AbsoluteUri, "state=[^&]+", "state=forged"))
        );

        await Assert
            .That(back.Headers.Location!.OriginalString)
            .IsEqualTo("/sign-in?problem=external-sign-in-failed");
    }

    [Test]
    public async Task A_signed_in_browser_refused_a_link_is_sent_back_to_the_account_page()
    {
        var alex = System.Google.CreatePerson();
        var (_, first) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        await GoogleFlow.Run(first, System.Google, "/api/auth/google/link", alex);
        var (_, second) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        using var navigating = CreateBrowser(navigating: true);
        navigating.SetCookies(second.Cookies);

        var taken = await GoogleFlow.Run(navigating, System.Google, "/api/auth/google/link", alex);
        var failed = await GoogleFlow.Run(
            navigating,
            System.Google,
            "/api/auth/google/link",
            System.Google.CreatePerson(),
            callback => new Uri(Regex.Replace(callback.AbsoluteUri, "state=[^&]+", "state=forged"))
        );

        await Assert
            .That(taken.Headers.Location!.OriginalString)
            .IsEqualTo("/account?problem=external-login-taken");
        await Assert
            .That(failed.Headers.Location!.OriginalString)
            .IsEqualTo("/account?problem=external-sign-in-failed");
    }

    [Test]
    public async Task A_browser_that_links_google_is_sent_back_to_where_it_asked()
    {
        var (_, signedIn) = await CreatePasskeyAccountAsync(new SoftwareAuthenticator());
        using var navigating = CreateBrowser(navigating: true);
        navigating.SetCookies(signedIn.Cookies);

        var back = await GoogleFlow.Run(
            navigating,
            System.Google,
            $"/api/auth/google/link?returnUrl={Uri.EscapeDataString("/account?linked=google")}",
            System.Google.CreatePerson()
        );

        await Assert
            .That(back.Headers.Location!.OriginalString)
            .IsEqualTo("/account?linked=google");
    }

    private Browser CreateBrowser(bool navigating = false) =>
        new(System.App.GetEndpoint("api", "http"), followRedirects: false, navigating);

    private async Task<(AccountBody Account, Browser SignedIn)> CreatePasskeyAccountAsync(
        SoftwareAuthenticator passkey
    )
    {
        using var web = new Browser(System.App.GetEndpoint("web", "http"));
        var email = $"sam.{Guid.NewGuid():N}@example.com";
        var begin = await web.Post("/api/auth/register/begin", new { email, displayName = "Sam" });
        var options = await begin.Content.ReadAsStringAsync();
        var finish = await web.Post(
            "/api/auth/register/finish",
            passkey.Register(options, web.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var account = (await finish.Content.ReadFromJsonAsync<AccountBody>())!;

        var api = CreateBrowser();
        api.SetCookies(web.Cookies);
        return (account, api);
    }

    private static async Task<JsonElement> GetSignInMethodsAsync(Browser browser)
    {
        var response = await browser.Get("/api/auth/sign-in-methods");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task AssertProblem(HttpResponseMessage response, string slug)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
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
}
