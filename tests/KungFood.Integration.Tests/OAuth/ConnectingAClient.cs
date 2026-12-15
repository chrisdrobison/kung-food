using System.Net;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;

namespace KungFood.Integration.Tests.OAuth;

// The authorization server of [ADR 0080](../../../doc/decisions/0080-oauth-authorization-server.md), over HTTP on the real system, with the client's document served by a stand-in.
// What OpenIddict does by itself is not tested again here; these are the rules we chose and the places we closed.
public class ConnectingAClient
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private OAuthRequest NewRequest(Browser browser, string redirect = OAuthRequest.Redirect) =>
        new(
            System.Clients.Serve(Guid.NewGuid().ToString("N"), [redirect, "http://127.0.0.1/cb"]),
            browser.Origin,
            redirect
        );

    private static async Task<string> CodeAsync(OAuthPerson person, OAuthRequest request)
    {
        var first = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(first.Headers.Location!.OriginalString).StartsWith("/consent?");
        var decided = await person.Browser.Post(
            "/api/oauth/consent",
            new
            {
                query = request.Query(),
                allow = true,
                householdId = person.Household,
                permissions = new[] { "ChangeShoppingList" },
            }
        );
        await Assert.That(decided.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var second = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var back = OAuthRequest.Parse(second);
        await Assert.That(OAuthRequest.Param(back, "state")).IsEqualTo(request.State);
        return OAuthRequest.Param(back, "code")!;
    }

    private static async Task<(string Access, string Refresh)> TokensAsync(
        HttpResponseMessage response
    )
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var json = await OAuthRequest.JsonOf(response);
        return (
            json.GetProperty("access_token").GetString()!,
            json.GetProperty("refresh_token").GetString()!
        );
    }

    [Test]
    public async Task A_member_who_allows_it_gives_the_client_a_code_that_gets_tokens_for_the_scopes_chosen()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        request.Scope = "shopping:write plan:write offline_access";

        var code = await CodeAsync(person, request);
        var response = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code),
            withRequestHeader: false
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var json = await OAuthRequest.JsonOf(response);
        await Assert.That(json.GetProperty("token_type").GetString()).IsEqualTo("Bearer");
        await Assert.That(json.GetProperty("expires_in").GetInt32()).IsBetween(3590, 3600);
        await Assert.That(json.GetProperty("access_token").GetString()).IsNotEmpty();
        await Assert.That(json.GetProperty("refresh_token").GetString()).IsNotEmpty();
        await Assert
            .That(json.GetProperty("scope").GetString()!.Split(' '))
            .IsEquivalentTo(["shopping:write", "offline_access"]);
    }

    [Test]
    public async Task A_member_who_denies_it_sends_the_client_back_with_access_denied_and_the_issuer()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        await person.Browser.Get(request.AuthorizePath);
        await person.Browser.Post(
            "/api/oauth/consent",
            new { query = request.Query(), allow = false }
        );

        var response = await person.Browser.Get(request.AuthorizePath);

        var back = OAuthRequest.Parse(response);
        await Assert.That(back.GetLeftPart(UriPartial.Path)).IsEqualTo(OAuthRequest.Redirect);
        await Assert.That(OAuthRequest.Param(back, "error")).IsEqualTo("access_denied");
        await Assert.That(OAuthRequest.Param(back, "iss")).IsEqualTo(person.Browser.Origin + "/");
        await Assert.That(OAuthRequest.Param(back, "code")).IsNull();
    }

    [Test]
    public async Task A_request_without_a_challenge_or_with_a_plain_one_is_refused_and_not_sent_to_the_client()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var missing = NewRequest(person.Browser);
        missing.ChallengeMethod = null;
        missing.Challenge = "";
        var plain = NewRequest(person.Browser);
        plain.ChallengeMethod = "plain";

        foreach (var request in new[] { missing, plain })
        {
            var response = await person.Browser.Get(request.AuthorizePath);

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert.That(response.Headers.Location).IsNull();
            await Assert
                .That(await response.Content.ReadAsStringAsync())
                .Contains("invalid_request");
        }
    }

    [Test]
    public async Task A_request_without_the_resource_or_for_another_one_is_refused_at_the_authorization_endpoint()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var none = NewRequest(person.Browser);
        none.OmitResource = true;
        var other = NewRequest(person.Browser);
        other.ResourceInQuery = "https://elsewhere.example/mcp";

        foreach (var request in new[] { none, other })
        {
            var response = await person.Browser.Get(request.AuthorizePath);

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert
                .That(await response.Content.ReadAsStringAsync())
                .Contains("invalid_target");
        }
    }

    [Test]
    public async Task A_token_request_without_the_resource_or_for_another_one_is_refused_and_the_code_is_not_spent_on_it()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        var code = await CodeAsync(person, request);

        var none = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code, omitResource: true),
            withRequestHeader: false
        );
        var other = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code, "https://elsewhere.example/mcp"),
            withRequestHeader: false
        );

        await Assert.That(none.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(none)).GetProperty("error").GetString())
            .IsEqualTo("invalid_target");
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(other)).GetProperty("error").GetString())
            .IsEqualTo("invalid_target");
    }

    [Test]
    public async Task A_redirect_address_the_document_does_not_list_is_never_redirected_to()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var clientId = System.Clients.Serve(Guid.NewGuid().ToString("N"), [OAuthRequest.Redirect]);
        var listed = new OAuthRequest(clientId, person.Browser.Origin);
        var unlisted = new OAuthRequest(
            clientId,
            person.Browser.Origin,
            "https://evil.example/steal"
        );
        var response = await person.Browser.Get(unlisted.AuthorizePath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(response.Headers.Location).IsNull();
        await Assert
            .That((await person.Browser.Get(listed.AuthorizePath)).Headers.Location!.OriginalString)
            .StartsWith("/consent?");
    }

    [Test]
    public async Task A_loopback_redirect_on_a_port_the_document_did_not_list_is_accepted()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var clientId = System.Clients.Serve(Guid.NewGuid().ToString("N"), ["http://127.0.0.1/cb"]);
        var request = new OAuthRequest(
            clientId,
            person.Browser.Origin,
            "http://127.0.0.1:53124/cb"
        );

        var code = await CodeAsync(person, request);
        var tokens = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code),
            withRequestHeader: false
        );

        await Assert.That(tokens.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_code_used_twice_is_refused_and_the_tokens_it_gave_stop_working()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        var code = await CodeAsync(person, request);
        var (_, refresh) = await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CodeForm(code),
                withRequestHeader: false
            )
        );

        var again = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code),
            withRequestHeader: false
        );
        var refreshed = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(refresh),
            withRequestHeader: false
        );

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(again)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
        await Assert.That(refreshed.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(refreshed)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
    }

    [Test]
    public async Task A_refresh_token_gives_a_new_pair_and_the_old_one_replayed_after_the_leeway_ends_the_whole_grant()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        var code = await CodeAsync(person, request);
        var (_, first) = await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CodeForm(code),
                withRequestHeader: false
            )
        );

        var (_, second) = await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.RefreshForm(first),
                withRequestHeader: false
            )
        );
        var withinLeeway = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(first),
            withRequestHeader: false
        );
        await Task.Delay(TimeSpan.FromSeconds(31));
        var afterLeeway = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(first),
            withRequestHeader: false
        );
        var newest = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(second),
            withRequestHeader: false
        );

        await Assert.That(second).IsNotEqualTo(first);
        await Assert.That(withinLeeway.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(afterLeeway.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.JsonOf(afterLeeway)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
        await Assert.That(newest.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Many_first_requests_for_a_client_the_server_has_not_met_all_reach_the_consent_page()
    {
        var clientId = System.Clients.Serve(Guid.NewGuid().ToString("N"), [OAuthRequest.Redirect]);
        var origin = System.App.GetEndpoint("web", "http");

        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 12)
                .Select(async _ =>
                {
                    using var browser = new Browser(origin, followRedirects: false);
                    return await browser.Get(
                        new OAuthRequest(clientId, browser.Origin).AuthorizePath
                    );
                })
        );

        await Assert
            .That(responses.Select(r => r.StatusCode))
            .DoesNotContain(HttpStatusCode.InternalServerError);
        await Assert
            .That(responses.All(r => r.Headers.Location!.OriginalString.StartsWith("/consent?")))
            .IsTrue();
    }

    [Test]
    public async Task Another_member_cannot_use_the_answer_given_for_my_request_nor_one_given_for_another_request()
    {
        using var sam = await OAuthPerson.RegisterAsync(System, "Sam");
        using var robin = await OAuthPerson.RegisterAsync(System, "Robin");
        var request = NewRequest(sam.Browser);
        await sam.Browser.Get(request.AuthorizePath);
        await sam.Browser.Post(
            "/api/oauth/consent",
            new
            {
                query = request.Query(),
                allow = true,
                householdId = sam.Household,
            }
        );
        robin.Browser.SetCookies(
            sam.Browser.Cookies.Where(c => c.Key == "kf.oauth-consent")
                .ToDictionary(c => c.Key, c => c.Value)
                .Concat(robin.Browser.Cookies)
                .ToDictionary(c => c.Key, c => c.Value)
        );
        var other = new OAuthRequest(request.ClientId, sam.Browser.Origin);

        var robins = await robin.Browser.Get(request.AuthorizePath);
        var anotherRequest = await sam.Browser.Get(other.AuthorizePath);

        await Assert.That(robins.Headers.Location!.OriginalString).StartsWith("/consent?");
        await Assert.That(anotherRequest.Headers.Location!.OriginalString).StartsWith("/consent?");
    }

    [Test]
    public async Task A_member_cannot_allow_it_in_a_household_that_is_not_theirs()
    {
        using var sam = await OAuthPerson.RegisterAsync(System, "Sam");
        using var robin = await OAuthPerson.RegisterAsync(System, "Robin");
        var request = NewRequest(sam.Browser);
        await sam.Browser.Get(request.AuthorizePath);

        var decided = await sam.Browser.Post(
            "/api/oauth/consent",
            new
            {
                query = request.Query(),
                allow = true,
                householdId = robin.Household,
            }
        );

        await Assert.That(decided.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(sam.Browser.Cookies.ContainsKey("kf.oauth-consent")).IsFalse();
        await Assert
            .That((await sam.Browser.Get(request.AuthorizePath)).Headers.Location!.OriginalString)
            .StartsWith("/consent?");
    }

    [Test]
    public async Task A_request_with_no_scope_ends_with_an_access_token_and_a_refresh_token_that_works()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        request.Scope = null;
        var code = await CodeAsync(person, request);

        var response = await person.Browser.Post(
            "/oauth/token",
            request.CodeForm(code),
            withRequestHeader: false
        );

        var json = await OAuthRequest.JsonOf(response);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(json.TryGetProperty("access_token", out _)).IsTrue();
        await Assert.That(json.TryGetProperty("refresh_token", out var refresh)).IsTrue();
        var refreshed = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(refresh.GetString()!),
            withRequestHeader: false
        );
        await Assert.That(refreshed.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_client_whose_document_cannot_be_fetched_for_a_moment_can_still_refresh_but_cannot_start_a_new_connection()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        var code = await CodeAsync(person, request);
        var (_, refresh) = await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CodeForm(code),
                withRequestHeader: false
            )
        );
        try
        {
            System.Clients.Behave(request.ClientId, ClientSiteMode.ServerError);
            var (_, next) = await TokensAsync(
                await person.Browser.Post(
                    "/oauth/token",
                    request.RefreshForm(refresh),
                    withRequestHeader: false
                )
            );
            System.Clients.Behave(request.ClientId, ClientSiteMode.Down);
            var again = await person.Browser.Post(
                "/oauth/token",
                request.RefreshForm(next),
                withRequestHeader: false
            );
            var fresh = await person.Browser.Get(request.AuthorizePath);

            await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.OK);
            await Assert
                .That(fresh.Headers.Location?.OriginalString ?? "")
                .DoesNotStartWith("/consent");
            await Assert.That((int)fresh.StatusCode).IsGreaterThanOrEqualTo(400);
        }
        finally
        {
            System.Clients.Behave(request.ClientId, ClientSiteMode.Serving);
        }
    }

    [Test]
    public async Task A_client_whose_document_is_now_refused_cannot_refresh()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = NewRequest(person.Browser);
        var code = await CodeAsync(person, request);
        var (_, refresh) = await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CodeForm(code),
                withRequestHeader: false
            )
        );
        System.Clients.Replace(
            request.ClientId,
            $$"""{"client_id":"{{request.ClientId}}","client_name":"X","redirect_uris":["{{OAuthRequest.Redirect}}"],"client_secret":"s"}"""
        );

        var refreshed = await person.Browser.Post(
            "/oauth/token",
            request.RefreshForm(refresh),
            withRequestHeader: false
        );

        await Assert.That(refreshed.StatusCode).IsNotEqualTo(HttpStatusCode.OK);
        await Assert
            .That((await OAuthRequest.JsonOf(refreshed)).GetProperty("error").GetString())
            .IsEqualTo("invalid_client");
    }
}
